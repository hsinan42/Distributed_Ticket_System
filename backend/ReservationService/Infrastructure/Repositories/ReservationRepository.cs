using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReservationService.Business.Abstractions;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using ReservationService.Infrastructure.Persistence;

namespace ReservationService.Infrastructure.Repositories
{
    public sealed class ReservationRepository(
        ReservationDbContext context,
        ILogger<ReservationRepository> logger) : IReservationRepository
    {
        public async Task<CreateHoldResult> TryCreateHoldAsync(
            IReadOnlyList<Reservation> reservations,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
        {
            var userId = reservations[0].UserId;
            var eventId = reservations[0].EventId;
            var ticketIds = reservations.Select(x => x.TicketId).Order().ToArray();

            try
            {
                await using var transaction = await context.Database
                    .BeginTransactionAsync(cancellationToken);

                // Serializes one user's requests for one event, so parallel calls cannot
                // create two holds and hoard seats.
                var holderKey = $"{userId}:{eventId}";
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({holderKey}, 0))",
                    cancellationToken);

                var existing = await GetActiveHoldAsync(userId, eventId, now, cancellationToken);

                if (existing.Count > 0)
                    return new CreateHoldResult(CreateHoldOutcome.UserAlreadyHolds, existing[0].HoldId);

                // Sorted order: two overlapping requests cannot wait on each other in a cycle.
                foreach (var ticketId in ticketIds)
                {
                    var inventory = new TicketInventory(ticketId);

                    await context.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO "TicketInventories"
                            ("Id", "TicketId", "Status", "Version", "IsDeleted", "CreatedAt")
                        VALUES
                            ({inventory.Id}, {inventory.TicketId},
                            {(int)TicketAvailabilityStatus.Available}, {0L},
                            {false}, {inventory.CreatedAt})
                        ON CONFLICT ("TicketId") DO NOTHING
                        """, cancellationToken);
                }

                var inventories = await context.TicketInventories
                    .Where(x => ticketIds.Contains(x.TicketId))
                    .ToListAsync(cancellationToken);

                // Optimistic concurrency: Version is checked when the updates are saved.
                if (inventories.Count != ticketIds.Length || !inventories.All(x => x.TryReserve()))
                    return new CreateHoldResult(CreateHoldOutcome.SeatsTaken);

                context.Reservations.AddRange(reservations);

                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return new CreateHoldResult(CreateHoldOutcome.Created);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new CreateHoldResult(CreateHoldOutcome.SeatsTaken);
            }
            catch (DbUpdateException exception) when (
                exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "UX_Reservations_ActiveTicket"
                })
            {
                return new CreateHoldResult(CreateHoldOutcome.SeatsTaken);
            }
        }

        public async Task<IReadOnlyList<Reservation>> GetHoldAsync(
            Guid holdId,
            CancellationToken cancellationToken = default)
            => await context.Reservations.AsNoTracking()
                .Where(x => x.HoldId == holdId && !x.IsDeleted)
                .OrderBy(x => x.TicketId)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<Reservation>> GetActiveHoldAsync(
            Guid userId,
            Guid eventId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
            => await context.Reservations.AsNoTracking()
                .Where(x => x.UserId == userId
                    && x.EventId == eventId
                    && x.Status == ReservationStatus.Pending
                    && x.ExpiresAt > now
                    && !x.IsDeleted)
                .OrderBy(x => x.TicketId)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<Reservation>> ListTakenAsync(
            Guid eventId,
            CancellationToken cancellationToken = default)
            => await context.Reservations.AsNoTracking()
                .Where(x => x.EventId == eventId
                    && (x.Status == ReservationStatus.Pending
                        || x.Status == ReservationStatus.Confirmed)
                    && !x.IsDeleted)
                .ToListAsync(cancellationToken);

        public async Task<CancelHoldResult> CancelHoldAsync(
            Guid holdId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await context.Database
                .BeginTransactionAsync(cancellationToken);

            var hold = await LockHoldAsync(holdId, cancellationToken);

            if (hold.Count == 0 || hold[0].UserId != userId)
                return new CancelHoldResult(CancelHoldOutcome.NotFound, []);

            if (!hold.All(x => x.CanUserCancel))
                return new CancelHoldResult(CancelHoldOutcome.NotCancellable, []);

            var inventories = await LockInventoriesAsync(
                hold.Select(x => x.TicketId).ToArray(), cancellationToken);

            foreach (var reservation in hold)
            {
                var inventory = inventories.SingleOrDefault(x => x.TicketId == reservation.TicketId);

                if (!reservation.TryCancel() || inventory is null || !inventory.TryRelease())
                    throw new InvalidOperationException(
                        $"Cannot cancel reservation {reservation.Id}: inventory state is inconsistent.");
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new CancelHoldResult(CancelHoldOutcome.Cancelled, hold);
        }

        public async Task<IReadOnlyList<Reservation>> LockHoldAsync(
            Guid holdId,
            CancellationToken cancellationToken = default)
            => await context.Reservations
                .FromSqlInterpolated($"""
                    SELECT * FROM "Reservations"
                    WHERE "HoldId" = {holdId} AND NOT "IsDeleted"
                    ORDER BY "TicketId"
                    FOR UPDATE
                    """)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<TicketInventory>> LockInventoriesAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default)
        {
            var ids = ticketIds.ToArray();

            return await context.TicketInventories
                .FromSqlInterpolated($"""
                    SELECT * FROM "TicketInventories"
                    WHERE "TicketId" = ANY({ids})
                    ORDER BY "TicketId"
                    FOR UPDATE
                    """)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Reservation>> ExpireDueAsync(
            DateTimeOffset now,
            int batchSize,
            Action<IReadOnlyList<Reservation>> beforeCommit,
            CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

            await using var transaction = await context.Database
                .BeginTransactionAsync(cancellationToken);

            var reservations = await context.Reservations
                .FromSqlInterpolated($"""
                    SELECT * FROM "Reservations"
                    WHERE "Status" = {(int)ReservationStatus.Pending}
                        AND "ExpiresAt" <= {now}
                        AND NOT "IsDeleted"
                    ORDER BY "ExpiresAt", "HoldId", "TicketId"
                    LIMIT {batchSize}
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(cancellationToken);

            if (reservations.Count == 0)
                return reservations;

            var inventories = await LockInventoriesAsync(
                reservations.Select(x => x.TicketId).ToArray(), cancellationToken);

            foreach (var reservation in reservations)
            {
                var inventory = inventories.SingleOrDefault(x => x.TicketId == reservation.TicketId);
                reservation.TryExpire(now);

                // One broken row must not stop every other reservation from expiring.
                if (inventory is null || !inventory.TryRelease())
                {
                    logger.LogError(
                        "Reservation {ReservationId} expired but its inventory was not in the reserved state.",
                        reservation.Id);
                }
            }

            beforeCommit(reservations);

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return reservations;
        }
    }
}
