using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Business.Abstractions;
using OrderService.Domain.Entities;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Infrastructure.Repositories;

public sealed class OrderRepository(OrderDbContext context) : IOrderRepository
{
    private const int HistoryLimit = 100;

    public Task<IdempotencyRecord?> FindIdempotencyRecordAsync(
        Guid userId,
        string key,
        CancellationToken cancellationToken = default)
        => context.IdempotencyRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId && x.Key == key, cancellationToken);

    public async Task<CreateOrderOutcome> TryCreateAsync(
        Order order,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default)
    {
        context.Orders.Add(order);
        context.IdempotencyRecords.Add(record);

        try
        {
            // One SaveChanges is one transaction: order, key and outbox row commit together.
            await context.SaveChangesAsync(cancellationToken);
            return CreateOrderOutcome.Created;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            } violation)
        {
            context.ChangeTracker.Clear();

            return violation.ConstraintName == "UX_Orders_ActiveHold"
                ? CreateOrderOutcome.HoldAlreadyOrdered
                : CreateOrderOutcome.DuplicateKey;
        }
    }

    public Task<Order?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
        => context.Orders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == orderId, cancellationToken);

    public async Task<IReadOnlyList<Order>> ListByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await context.Orders.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(HistoryLimit)
            .ToListAsync(cancellationToken);

    public async Task<Order?> LockAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Orders" WHERE "Id" = {orderId} FOR UPDATE""", cancellationToken);

        return await context.Orders.SingleOrDefaultAsync(x => x.Id == orderId, cancellationToken);
    }
}
