using Microsoft.EntityFrameworkCore;
using OrderService.Business.Abstractions;
using OrderService.Business.DTOs;
using OrderService.Business.Services;
using OrderService.Infrastructure.Persistence;
using OrderService.Infrastructure.Repositories;
using Ticketing.Shared.Errors;
using Ticketing.Shared.Messaging;

namespace Ticketing.Tests;

[Collection(PostgresCollection.Name)]
public sealed class OrderIntegrationTests(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parallel_requests_with_one_key_create_one_order_and_one_event()
    {
        var shop = new FakeServices();
        var request = new CreateOrderRequest(shop.Hold.HoldId, "tok_success");
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(_ => Task.Run(() => CreateAsync(shop, key, request), Token)));

        Assert.All(responses, x => Assert.Equal(202, x.StatusCode));
        Assert.Single(responses.Select(x => x.Body).Distinct());
        Assert.Equal(1, responses.Count(x => !x.Replayed));

        await using var context = postgres.Orders();
        var order = await context.Orders.SingleAsync(x => x.HoldId == shop.Hold.HoldId, Token);
        var events = await context.Set<OutboxMessage>().ToListAsync(Token);
        Assert.Single(events, x => x.Payload.Contains(order.Id.ToString()));
    }

    [Fact]
    public async Task A_key_cannot_be_reused_for_a_different_request()
    {
        var shop = new FakeServices();
        var key = Guid.NewGuid().ToString();
        await CreateAsync(shop, key, new CreateOrderRequest(shop.Hold.HoldId, "tok_success"));

        await Assert.ThrowsAsync<BusinessValidationException>(
            () => CreateAsync(shop, key, new CreateOrderRequest(shop.Hold.HoldId, "tok_declined")));
    }

    [Fact]
    public async Task A_hold_cannot_be_ordered_twice_with_different_keys()
    {
        var shop = new FakeServices();
        var request = new CreateOrderRequest(shop.Hold.HoldId, "tok_success");
        await CreateAsync(shop, Guid.NewGuid().ToString(), request);

        await Assert.ThrowsAsync<ConflictException>(
            () => CreateAsync(shop, Guid.NewGuid().ToString(), request));
    }

    private async Task<IdempotentResponse> CreateAsync(FakeServices shop, string key, CreateOrderRequest request)
    {
        await using var context = postgres.Orders();
        var manager = new OrderManager(
            new OrderRepository(context), shop, shop, new EfOutbox<OrderDbContext>(context), TimeProvider.System);

        return await manager.CreateAsync(shop.Hold.UserId, key, request, Token);
    }

    private sealed class FakeServices : IReservationClient, ICatalogClient
    {
        private readonly Guid _ticketId = Guid.NewGuid();

        public FakeServices()
        {
            Hold = new HoldSnapshot(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(10),
                "Pending", null, [new HoldItemSnapshot(Guid.NewGuid(), _ticketId)]);
        }

        public HoldSnapshot Hold { get; }

        public Task<HoldSnapshot?> GetHoldAsync(Guid holdId, CancellationToken cancellationToken = default)
            => Task.FromResult<HoldSnapshot?>(Hold);

        public Task<IReadOnlyList<TicketSnapshot>> GetTicketsAsync(
            IReadOnlyCollection<Guid> ticketIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<TicketSnapshot>>(
            [
                new(_ticketId, Hold.EventId, true, "A-1", 190m, "Film", "Salon 1",
                    DateTimeOffset.UtcNow.AddDays(1))
            ]);
    }
}
