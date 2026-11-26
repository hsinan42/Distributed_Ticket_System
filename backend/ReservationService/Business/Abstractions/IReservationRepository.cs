using ReservationService.Domain.Entities;

namespace ReservationService.Business.Abstractions
{
    public enum CreateHoldOutcome
    {
        Created,
        SeatsTaken,
        UserAlreadyHolds
    }

    public sealed record CreateHoldResult(CreateHoldOutcome Outcome, Guid? ExistingHoldId = null);

    public enum CancelHoldOutcome
    {
        Cancelled,
        NotFound,
        NotCancellable
    }

    public sealed record CancelHoldResult(
        CancelHoldOutcome Outcome,
        IReadOnlyList<Reservation> Released);

    public interface IReservationRepository
    {
        /// <summary>Reserves every seat of the hold or none of them.</summary>
        Task<CreateHoldResult> TryCreateHoldAsync(
            IReadOnlyList<Reservation> reservations,
            DateTimeOffset now,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Reservation>> GetHoldAsync(
            Guid holdId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Reservation>> GetActiveHoldAsync(
            Guid userId,
            Guid eventId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default);

        /// <summary>Pending and confirmed reservations of an event.</summary>
        Task<IReadOnlyList<Reservation>> ListTakenAsync(
            Guid eventId,
            CancellationToken cancellationToken = default);

        Task<CancelHoldResult> CancelHoldAsync(
            Guid holdId,
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Loads a hold with row locks. Only valid inside an open transaction, such as the one
        /// around a message handler.
        /// </summary>
        Task<IReadOnlyList<Reservation>> LockHoldAsync(
            Guid holdId,
            CancellationToken cancellationToken = default);

        /// <summary>Row-locked inventory records; same transaction rule as <see cref="LockHoldAsync"/>.</summary>
        Task<IReadOnlyList<TicketInventory>> LockInventoriesAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default);

        /// <param name="beforeCommit">Runs in the same transaction with the rows that just expired.</param>
        Task<IReadOnlyList<Reservation>> ExpireDueAsync(
            DateTimeOffset now,
            int batchSize,
            Action<IReadOnlyList<Reservation>> beforeCommit,
            CancellationToken cancellationToken = default);
    }
}
