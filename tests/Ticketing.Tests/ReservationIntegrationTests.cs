using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Business.Concretes;
using ReservationService.Business.Configurations;
using ReservationService.Business.DTOs;
using ReservationService.Business.Sagas;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using ReservationService.Infrastructure.Persistence;
using ReservationService.Infrastructure.Repositories;
using Ticketing.Shared.Messaging;
using Reservation = ReservationService.Domain.Entities.Reservation;

namespace Ticketing.Tests;

/// <summary>
/// These tests deliberately run without the Redis gate: the guarantees must come from PostgreSQL.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ReservationIntegrationTests(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static List<Reservation> NewHold(Guid eventId, Guid userId, params Guid[] ticketIds)
    {
        var holdId = Guid.NewGuid();
        return ticketIds
            .Select(id => new Reservation(id, eventId, userId, holdId, DateTimeOffset.UtcNow.AddMinutes(10)))
            .ToList();
    }

    private static ReservationRepository Repository(ReservationDbContext context)
        => new(context, NullLogger<ReservationRepository>.Instance);

    private async Task<CreateHoldResult> CreateAsync(List<Reservation> hold)
    {
        await using var context = postgres.Reservations();
        return await Repository(context).TryCreateHoldAsync(hold, DateTimeOffset.UtcNow, Token);
    }

    private async Task<List<Reservation>> ActiveAsync(Guid eventId)
    {
        await using var context = postgres.Reservations();
        return (await Repository(context).ListTakenAsync(eventId, Token)).ToList();
    }

    [Fact]
    public async Task Many_users_racing_for_one_seat_produce_exactly_one_hold()
    {
        var eventId = Guid.NewGuid();
        var seat = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 60)
            .Select(_ => Task.Run(() => CreateAsync(NewHold(eventId, Guid.NewGuid(), seat)), Token)));

        Assert.Equal(1, results.Count(x => x.Outcome == CreateHoldOutcome.Created));
        Assert.Equal(59, results.Count(x => x.Outcome == CreateHoldOutcome.SeatsTaken));
        Assert.Single(await ActiveAsync(eventId));

        await using var context = postgres.Reservations();
        var inventory = await context.TicketInventories.SingleAsync(x => x.TicketId == seat, Token);
        Assert.Equal((TicketAvailabilityStatus.Reserved, 1L), (inventory.Status, inventory.Version));
    }

    [Fact]
    public async Task Overlapping_multi_seat_requests_never_share_or_split_a_hold()
    {
        var eventId = Guid.NewGuid();
        var seats = Enumerable.Range(0, 8).Select(_ => Guid.NewGuid()).ToArray();
        var random = new Random(42);
        var requests = Enumerable.Range(0, 60)
            .Select(_ => NewHold(eventId, Guid.NewGuid(), seats.OrderBy(_ => random.Next()).Take(3).ToArray()))
            .ToList();

        var results = await Task.WhenAll(requests.Select(x => Task.Run(() => CreateAsync(x), Token)));

        var active = await ActiveAsync(eventId);
        Assert.Equal(active.Count, active.Select(x => x.TicketId).Distinct().Count());
        Assert.All(active.GroupBy(x => x.HoldId), hold => Assert.Equal(3, hold.Count()));
        Assert.Equal(results.Count(x => x.Outcome == CreateHoldOutcome.Created) * 3, active.Count);
        Assert.NotEmpty(active);
    }

    [Fact]
    public async Task One_user_cannot_hoard_with_parallel_requests()
    {
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => Task.Run(() => CreateAsync(NewHold(eventId, userId, Guid.NewGuid())), Token)));

        Assert.Equal(1, results.Count(x => x.Outcome == CreateHoldOutcome.Created));
        Assert.Equal(11, results.Count(x => x.Outcome == CreateHoldOutcome.UserAlreadyHolds));
    }

    [Fact]
    public async Task Expiry_releases_seats_and_rejects_the_unpaid_order()
    {
        var hold = NewHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var orderId = Guid.NewGuid();
        await CreateAsync(hold);
        await DeliverAsync(OrderCreatedFor(hold, orderId));

        var later = new FixedTime(DateTimeOffset.UtcNow.AddHours(1));
        await using (var context = postgres.Reservations())
        {
            var manager = new ReservationExpirationManager(
                Repository(context), new EfOutbox<ReservationDbContext>(context), new SilentNotifier(), later);
            Assert.True(await manager.ExpireDueAsync(1000, Token) >= 2);
        }

        Assert.Empty(await ActiveAsync(hold[0].EventId));
        Assert.Single(await EventsForAsync<ReservationRejected>(orderId));

        // The seats can be taken again.
        var again = await CreateAsync(NewHold(hold[0].EventId, Guid.NewGuid(), hold[0].TicketId));
        Assert.Equal(CreateHoldOutcome.Created, again.Outcome);
    }

    [Fact]
    public async Task A_redelivered_message_is_handled_once()
    {
        var hold = NewHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var orderId = Guid.NewGuid();
        await CreateAsync(hold);
        var message = OrderCreatedFor(hold, orderId);

        var deliveries = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => DeliverAsync(message), Token)));

        Assert.Equal(1, deliveries.Count(processed => processed));
        Assert.Single(await EventsForAsync<ReservationLocked>(orderId));
    }

    [Fact]
    public async Task Successful_payment_sells_the_seats()
    {
        var hold = NewHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var orderId = Guid.NewGuid();
        await CreateAsync(hold);
        await DeliverAsync(OrderCreatedFor(hold, orderId));

        await DeliverAsync(new PaymentSucceeded(orderId, hold[0].HoldId, Guid.NewGuid(), 100m));

        var seat = Assert.Single(await ActiveAsync(hold[0].EventId));
        Assert.Equal(ReservationStatus.Confirmed, seat.Status);
        Assert.Single(await EventsForAsync<ReservationConfirmed>(orderId));
    }

    [Fact]
    public async Task Failed_payment_puts_the_seats_back_on_sale()
    {
        var hold = NewHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var orderId = Guid.NewGuid();
        await CreateAsync(hold);
        await DeliverAsync(OrderCreatedFor(hold, orderId));

        await DeliverAsync(new PaymentFailed(orderId, hold[0].HoldId, "declined"));

        Assert.Empty(await ActiveAsync(hold[0].EventId));
    }

    [Fact]
    public async Task Payment_for_a_cancelled_hold_is_rejected_so_it_can_be_refunded()
    {
        var hold = NewHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var orderId = Guid.NewGuid();
        await CreateAsync(hold);
        await using (var context = postgres.Reservations())
            await Repository(context).CancelHoldAsync(hold[0].HoldId, hold[0].UserId, Token);

        await DeliverAsync(new PaymentSucceeded(orderId, hold[0].HoldId, Guid.NewGuid(), 100m));

        Assert.Single(await EventsForAsync<ReservationRejected>(orderId));
    }

    private static OrderCreated OrderCreatedFor(List<Reservation> hold, Guid orderId)
        => new(orderId, hold[0].UserId, hold[0].HoldId, 100m, "TRY", "tok_success");

    /// <summary>Runs a saga handler exactly the way the RabbitMQ consumer does.</summary>
    private async Task<bool> DeliverAsync<TEvent>(TEvent message) where TEvent : IntegrationEvent
    {
        await using var context = postgres.Reservations();
        var repository = Repository(context);
        var outbox = new EfOutbox<ReservationDbContext>(context);
        var postCommit = new PostCommitActions();

        object instance = message switch
        {
            OrderCreated => new OrderCreatedHandler(
                repository, outbox, TimeProvider.System, Options.Create(new ReservationOptions())),
            PaymentSucceeded => new PaymentSucceededHandler(repository, outbox, new SilentNotifier(), postCommit),
            PaymentFailed => new PaymentFailedHandler(repository, new SilentNotifier(), postCommit),
            _ => throw new NotSupportedException(typeof(TEvent).Name)
        };
        var handler = (IIntegrationEventHandler<TEvent>)instance;

        return await InboxProcessor.ProcessOnceAsync(
            context, message.MessageId, "tests", token => handler.HandleAsync(message, token), Token);
    }

    private async Task<List<TEvent>> EventsForAsync<TEvent>(Guid orderId) where TEvent : IntegrationEvent
    {
        await using var context = postgres.Reservations();
        var rows = await context.Set<OutboxMessage>()
            .Where(x => x.Type == typeof(TEvent).Name)
            .ToListAsync(Token);

        return rows
            .Where(x => JsonDocument.Parse(x.Payload).RootElement.GetProperty("orderId").GetGuid() == orderId)
            .Select(x => JsonSerializer.Deserialize<TEvent>(x.Payload, MessageSerialization.Options)!)
            .ToList();
    }

    private sealed class SilentNotifier : ISeatNotifier
    {
        public Task NotifyAsync(
            Guid eventId, IReadOnlyList<SeatStateDto> changes, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
