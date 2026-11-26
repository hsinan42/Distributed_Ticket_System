using PaymentService.Domain.Entities;

namespace PaymentService.Business.Abstractions;

public sealed record ChargeResult(bool Succeeded, string? FailureReason = null);

public interface IPaymentGateway
{
    /// <param name="orderId">Sent as the provider idempotency key, so a retry never charges twice.</param>
    Task<ChargeResult> ChargeAsync(
        Guid orderId,
        string paymentToken,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default);

    Task RefundAsync(Guid orderId, decimal amount, CancellationToken cancellationToken = default);
}

public interface IPaymentRepository
{
    /// <summary>Loads the payment of an order with a row lock; needs an open transaction.</summary>
    Task<Payment?> LockByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    void Add(Payment payment);
}
