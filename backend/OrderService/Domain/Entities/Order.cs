using System.Security.Cryptography;

namespace OrderService.Domain.Entities;

public enum OrderStatus
{
    /// <summary>The saga is running: seats are being locked and paid for.</summary>
    Pending,
    Completed,
    Failed
}

/// <summary>A seat bought by an order, with the price at the moment of purchase.</summary>
public sealed class OrderItem
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TicketId { get; private set; }
    public string SeatLabel { get; private set; } = null!;
    public decimal Price { get; private set; }

    private OrderItem() { }

    public OrderItem(Guid ticketId, string seatLabel, decimal price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seatLabel);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price);

        TicketId = ticketId;
        SeatLabel = seatLabel;
        Price = price;
    }
}

public sealed class Order
{
    public const string DefaultCurrency = "TRY";

    // No 0/O or 1/I, so a code can be read out at the box office.
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly List<OrderItem> _items = [];

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public Guid HoldId { get; private set; }
    public Guid EventId { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public string? FailureReason { get; private set; }
    public bool IsRefunded { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = DefaultCurrency;

    // Snapshot of what was bought, so history stays correct if the catalog changes.
    public string Title { get; private set; } = null!;
    public string Venue { get; private set; } = null!;
    public DateTimeOffset StartsAt { get; private set; }

    public string? TicketCode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public IReadOnlyCollection<OrderItem> Items => _items;

    private Order() { }

    public Order(
        Guid userId,
        Guid holdId,
        Guid eventId,
        string title,
        string venue,
        DateTimeOffset startsAt,
        IReadOnlyCollection<OrderItem> items,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty || holdId == Guid.Empty || eventId == Guid.Empty)
            throw new ArgumentException("Identifiers cannot be empty.");

        if (items.Count == 0)
            throw new ArgumentException("An order needs at least one item.", nameof(items));

        UserId = userId;
        HoldId = holdId;
        EventId = eventId;
        Title = title;
        Venue = venue;
        StartsAt = startsAt.ToUniversalTime();
        CreatedAt = now;
        _items.AddRange(items);
        TotalAmount = _items.Sum(x => x.Price);
    }

    public bool TryComplete(DateTimeOffset now)
    {
        if (Status != OrderStatus.Pending)
            return false;

        Status = OrderStatus.Completed;
        TicketCode = NewTicketCode();
        UpdatedAt = now;
        return true;
    }

    public bool TryFail(string reason, DateTimeOffset now)
    {
        if (Status != OrderStatus.Pending)
            return false;

        Status = OrderStatus.Failed;
        FailureReason = reason;
        UpdatedAt = now;
        return true;
    }

    public void MarkRefunded(DateTimeOffset now)
    {
        // A completed order was fulfilled and is never silently turned into a refund.
        if (Status == OrderStatus.Completed)
            throw new InvalidOperationException($"Completed order {Id} cannot be marked refunded.");

        TryFail("Ödeme iade edildi.", now);
        IsRefunded = true;
        UpdatedAt = now;
    }

    private static string NewTicketCode()
    {
        var code = new string(RandomNumberGenerator.GetItems<char>(CodeAlphabet, 8));
        return $"{code[..4]}-{code[4..]}";
    }
}

/// <summary>
/// The stored outcome of a request made with an Idempotency-Key. A repeat of the same request
/// gets the same answer and creates nothing.
/// </summary>
public sealed class IdempotencyRecord
{
    public Guid UserId { get; private set; }
    public string Key { get; private set; } = null!;
    public string RequestHash { get; private set; } = null!;
    public int StatusCode { get; private set; }
    public string ResponseBody { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    private IdempotencyRecord() { }

    public IdempotencyRecord(
        Guid userId,
        string key,
        string requestHash,
        int statusCode,
        string responseBody,
        DateTimeOffset createdAt)
    {
        UserId = userId;
        Key = key;
        RequestHash = requestHash;
        StatusCode = statusCode;
        ResponseBody = responseBody;
        CreatedAt = createdAt;
    }
}
