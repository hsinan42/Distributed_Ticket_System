using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReservationService.Business.Abstractions;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using ReservationService.Infrastructure.Persistence;

namespace ReservationService.Infrastructure.Repositories
{
    public class ReservationRepository : Repository<Reservation>, IReservationRepository
    {
        public ReservationRepository(ReservationDbContext context) : base(context)
        {
        }

        public async Task<bool> TryCreateAsync(
            Reservation reservation,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await _context.Database
                .BeginTransactionAsync(cancellationToken);

            var inventory = new TicketInventory(reservation.TicketId);

            await _context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "TicketInventories"
                    ("Id", "TicketId", "Status", "Version", "IsDeleted", "CreatedAt")
                VALUES
                    ({inventory.Id}, {inventory.TicketId},
                    {(int)TicketAvailabilityStatus.Available}, {0L},
                    {false}, {inventory.CreatedAt})
                ON CONFLICT ("TicketId") DO NOTHING
                """, cancellationToken);

            inventory = await _context.TicketInventories
                .SingleAsync(
                    x => x.TicketId == reservation.TicketId,
                    cancellationToken);

            if (!inventory.TryReserve())
                return false;

            _dbSet.Add(reservation);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                return false;
            }
            catch (DbUpdateException exception) when (
                exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "UX_Reservations_ActiveTicket"
                })
            {
                return false;
            }
        }
    }
}