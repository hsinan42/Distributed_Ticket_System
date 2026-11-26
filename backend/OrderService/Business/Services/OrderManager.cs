using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderService.Business.Abstractions;
using OrderService.Business.DTOs;
using OrderService.Domain.Entities;
using Ticketing.Shared.Errors;
using Ticketing.Shared.Messaging;

namespace OrderService.Business.Services;

public sealed class OrderManager(
    IOrderRepository orders,
    IReservationClient reservations,
    ICatalogClient catalog,
    IOutbox outbox,
    TimeProvider timeProvider)
{
    private const int Accepted = 202;

    public async Task<IdempotentResponse> CreateAsync(
        Guid userId,
        string? idempotencyKey,
        CreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var key = idempotencyKey?.Trim();

        if (key is null || key.Length is < 8 or > 100)
            throw new BusinessValidationException(
                "Idempotency-Key başlığı zorunlu ve 8-100 karakter olmalı.");

        var requestHash = Hash(request);

        if (await ReplayAsync(userId, key, requestHash, cancellationToken) is { } earlier)
            return earlier;

        var now = timeProvider.GetUtcNow();
        var hold = await reservations.GetHoldAsync(request.HoldId, cancellationToken);

        if (hold is null || hold.UserId != userId)
            throw new NotFoundException("Koltuk seçimi bulunamadı.");

        if (hold.Status != "Pending" || hold.OrderId is not null || hold.ExpiresAt <= now)
        {
            // A parallel copy of this request may have locked the hold a moment ago.
            return await ReplayAsync(userId, key, requestHash, cancellationToken)
                ?? throw new ConflictException(
                    "Bu koltuk seçimi için ödeme başlatılamaz; süresi dolmuş veya zaten işleniyor.");
        }

        // Prices come from the catalog; anything the client claims about money is ignored.
        var tickets = await catalog.GetTicketsAsync(
            hold.Items.Select(x => x.TicketId).ToArray(), cancellationToken);

        if (tickets.Any(x => !x.CanReserve || x.EventId != hold.EventId))
            throw new BusinessValidationException("Bu seans satışa açık değil.");

        var order = new Order(
            userId,
            hold.HoldId,
            hold.EventId,
            tickets[0].Title,
            tickets[0].Venue,
            tickets[0].StartsAt,
            tickets.Select(x => new OrderItem(x.TicketId, x.SeatLabel, x.Price)).ToList(),
            now);

        outbox.Add(new OrderCreated(
            order.Id,
            userId,
            order.HoldId,
            order.TotalAmount,
            order.Currency,
            request.PaymentToken));

        var body = JsonSerializer.Serialize(OrderDto.From(order), MessageSerialization.Options);
        var record = new IdempotencyRecord(userId, key, requestHash, Accepted, body, now);

        var outcome = await orders.TryCreateAsync(order, record, cancellationToken);

        return outcome switch
        {
            CreateOrderOutcome.Created => new IdempotentResponse(Accepted, body, Replayed: false),
            CreateOrderOutcome.DuplicateKey =>
                await ReplayAsync(userId, key, requestHash, cancellationToken)
                    ?? throw new ConflictException("İstek şu anda işleniyor, tekrar deneyin."),
            _ => await ReplayAsync(userId, key, requestHash, cancellationToken)
                    ?? throw new ConflictException("Bu koltuk seçimi için zaten bir sipariş var.")
        };
    }

    public async Task<OrderDto> GetAsync(
        Guid orderId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);

        if (order is null || order.UserId != userId)
            throw new NotFoundException("Sipariş bulunamadı.");

        return OrderDto.From(order);
    }

    public async Task<IReadOnlyList<OrderDto>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => (await orders.ListByUserAsync(userId, cancellationToken))
            .Select(OrderDto.From)
            .ToList();

    private async Task<IdempotentResponse?> ReplayAsync(
        Guid userId,
        string key,
        string requestHash,
        CancellationToken cancellationToken)
    {
        var record = await orders.FindIdempotencyRecordAsync(userId, key, cancellationToken);

        if (record is null)
            return null;

        if (record.RequestHash != requestHash)
            throw new BusinessValidationException(
                "Bu Idempotency-Key farklı bir istek için kullanılmış.");

        return new IdempotentResponse(record.StatusCode, record.ResponseBody, Replayed: true);
    }

    private static string Hash(CreateOrderRequest request)
        => Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"{request.HoldId:N}|{request.PaymentToken}")));
}
