using EventService.Domain.Entities;
using EventService.Domain.Enums;
using OrderService.Domain.Entities;
using PaymentService.Domain.Entities;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using Reservation = ReservationService.Domain.Entities.Reservation;

namespace Ticketing.Tests;

public sealed class ReservationDomainTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static Reservation NewReservation()
        => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now.AddMinutes(10));

    [Fact]
    public void Only_the_locking_order_can_confirm()
    {
        var reservation = NewReservation();
        var order = Guid.NewGuid();

        Assert.True(reservation.TryLock(order, Now, Now.AddMinutes(2)));
        Assert.False(reservation.TryLock(Guid.NewGuid(), Now, Now.AddMinutes(2)));
        Assert.False(reservation.TryConfirm(Guid.NewGuid()));
        Assert.True(reservation.TryConfirm(order));
        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
    }

    [Fact]
    public void A_user_cannot_cancel_once_payment_started()
    {
        var reservation = NewReservation();
        Assert.True(reservation.CanUserCancel);

        reservation.TryLock(Guid.NewGuid(), Now, Now.AddMinutes(2));

        Assert.False(reservation.CanUserCancel);
        // The saga still releases the seat if that payment fails.
        Assert.True(reservation.TryCancel());
    }

    [Fact]
    public void A_due_reservation_cannot_be_locked()
        => Assert.False(NewReservation().TryLock(Guid.NewGuid(), Now.AddHours(1), Now.AddHours(2)));

    [Fact]
    public void A_confirmed_reservation_never_expires_or_cancels()
    {
        var reservation = NewReservation();
        var order = Guid.NewGuid();
        reservation.TryLock(order, Now, Now.AddMinutes(2));
        reservation.TryConfirm(order);

        Assert.False(reservation.TryExpire(Now.AddDays(1)));
        Assert.False(reservation.TryCancel());
    }

    [Fact]
    public void Inventory_can_only_be_sold_after_it_was_reserved()
    {
        var inventory = new TicketInventory(Guid.NewGuid());

        Assert.False(inventory.TrySell());
        Assert.True(inventory.TryReserve());
        Assert.False(inventory.TryReserve());
        Assert.True(inventory.TrySell());
        Assert.False(inventory.TryRelease());
        Assert.Equal(2, inventory.Version);
    }
}

public sealed class CinemaDomainTests
{
    private static readonly Hall Hall = new("Test", "2D", rows: 4, seatsPerRow: 8, aisleAfter: [2, 6], vipRows: 1);

    [Fact]
    public void Hall_places_every_seat_once_and_leaves_walkways()
    {
        var seats = Hall.GenerateSeats().ToList();

        Assert.Equal(Hall.Capacity, seats.Count);
        Assert.Equal(seats.Count, seats.Select(x => x.Label).Distinct().Count());
        Assert.Equal(
            [0, 1, 3, 4, 5, 6, 8, 9],
            seats.Where(x => x.RowIndex == 0).Select(x => x.Column));
    }

    [Fact]
    public void Back_rows_are_vip_and_cost_more()
    {
        var movie = new Movie { Title = "Film", DurationMinutes = 90 };

        var showtime = EventService.Domain.Entities.Event.CreateShowtime(
            movie, Hall, DateTimeOffset.UtcNow.AddDays(1), basePrice: 100m);

        var vip = showtime.Tickets.Where(x => x.SeatType == SeatType.Vip).ToList();
        Assert.Equal(8, vip.Count);
        Assert.All(vip, x => Assert.Equal((3, 140m), (x.RowIndex, x.Price)));
        Assert.All(showtime.Tickets.Except(vip), x => Assert.Equal(100m, x.Price));
        Assert.Equal(EventStatus.Published, showtime.Status);
    }
}

public sealed class OrderAndPaymentDomainTests
{
    private static Order NewOrder() => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Film", "Salon 1", DateTimeOffset.UtcNow,
        [new OrderItem(Guid.NewGuid(), "A-1", 100m), new OrderItem(Guid.NewGuid(), "A-2", 140m)],
        DateTimeOffset.UtcNow);

    [Fact]
    public void Total_is_the_sum_of_the_seats() => Assert.Equal(240m, NewOrder().TotalAmount);

    [Fact]
    public void A_finished_order_does_not_change_its_result()
    {
        var order = NewOrder();

        Assert.True(order.TryComplete(DateTimeOffset.UtcNow));
        Assert.False(order.TryFail("late", DateTimeOffset.UtcNow));
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", order.TicketCode);
        Assert.Throws<InvalidOperationException>(() => order.MarkRefunded(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void A_refund_keeps_the_original_failure_reason()
    {
        var order = NewOrder();
        order.TryFail("Ödeme süresi doldu.", DateTimeOffset.UtcNow);

        order.MarkRefunded(DateTimeOffset.UtcNow);

        Assert.True(order.IsRefunded);
        Assert.Equal("Ödeme süresi doldu.", order.FailureReason);
    }

    [Fact]
    public void Only_a_successful_payment_can_be_refunded_once()
    {
        var failed = Payment.Failed(Guid.NewGuid(), Guid.NewGuid(), 10m, "TRY", "no", DateTimeOffset.UtcNow);
        var paid = Payment.Succeeded(Guid.NewGuid(), Guid.NewGuid(), 10m, "TRY", DateTimeOffset.UtcNow);

        Assert.False(failed.TryRefund(DateTimeOffset.UtcNow));
        Assert.True(paid.TryRefund(DateTimeOffset.UtcNow));
        Assert.False(paid.TryRefund(DateTimeOffset.UtcNow));
    }
}
