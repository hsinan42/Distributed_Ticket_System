using System.ComponentModel.DataAnnotations;
using OrderService.Domain.Entities;

namespace OrderService.Business.DTOs;

/// <param name="PaymentToken">
/// Token from the (simulated) payment provider. Card numbers never reach this system.
/// </param>
public sealed record CreateOrderRequest(
    Guid HoldId,
    [Required, RegularExpression("^tok_[a-z_]{1,40}$")] string PaymentToken);

public sealed record OrderItemDto(Guid TicketId, string SeatLabel, decimal Price);

public sealed record OrderDto(
    Guid Id,
    Guid HoldId,
    Guid EventId,
    string Status,
    string? FailureReason,
    bool IsRefunded,
    decimal TotalAmount,
    string Currency,
    string Title,
    string Venue,
    DateTimeOffset StartsAt,
    string? TicketCode,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items)
{
    public static OrderDto From(Order order) => new(
        order.Id,
        order.HoldId,
        order.EventId,
        order.Status.ToString(),
        order.FailureReason,
        order.IsRefunded,
        order.TotalAmount,
        order.Currency,
        order.Title,
        order.Venue,
        order.StartsAt,
        order.TicketCode,
        order.CreatedAt,
        order.Items
            .OrderBy(x => x.SeatLabel, StringComparer.Ordinal)
            .Select(x => new OrderItemDto(x.TicketId, x.SeatLabel, x.Price))
            .ToList());
}

/// <summary>The HTTP answer to a create request, either new or replayed.</summary>
public sealed record IdempotentResponse(int StatusCode, string Body, bool Replayed);

public sealed record HoldItemSnapshot(Guid ReservationId, Guid TicketId);

public sealed record HoldSnapshot(
    Guid HoldId,
    Guid EventId,
    Guid UserId,
    DateTimeOffset ExpiresAt,
    string Status,
    Guid? OrderId,
    IReadOnlyList<HoldItemSnapshot> Items);

public sealed record TicketSnapshot(
    Guid TicketId,
    Guid EventId,
    bool CanReserve,
    string SeatLabel,
    decimal Price,
    string Title,
    string Venue,
    DateTimeOffset StartsAt);
