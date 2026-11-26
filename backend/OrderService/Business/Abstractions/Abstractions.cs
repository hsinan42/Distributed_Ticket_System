using OrderService.Business.DTOs;
using OrderService.Domain.Entities;

namespace OrderService.Business.Abstractions;

public interface IReservationClient
{
    Task<HoldSnapshot?> GetHoldAsync(Guid holdId, CancellationToken cancellationToken = default);
}

public interface ICatalogClient
{
    Task<IReadOnlyList<TicketSnapshot>> GetTicketsAsync(
        IReadOnlyCollection<Guid> ticketIds,
        CancellationToken cancellationToken = default);
}

public enum CreateOrderOutcome
{
    Created,
    DuplicateKey,
    HoldAlreadyOrdered
}

public interface IOrderRepository
{
    Task<IdempotencyRecord?> FindIdempotencyRecordAsync(
        Guid userId,
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>Saves the order, its idempotency record and any queued events atomically.</summary>
    Task<CreateOrderOutcome> TryCreateAsync(
        Order order,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default);

    Task<Order?> GetAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Loads an order with a row lock; only valid inside an open transaction.</summary>
    Task<Order?> LockAsync(Guid orderId, CancellationToken cancellationToken = default);
}
