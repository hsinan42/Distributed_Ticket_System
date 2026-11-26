using Microsoft.Extensions.Options;
using PaymentService.Business.Abstractions;

namespace PaymentService.Infrastructure.ExternalServices;

public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public int LatencyMilliseconds { get; init; } = 800;
    public int TimeoutMilliseconds { get; init; } = 4000;
}

/// <summary>
/// Stands in for a real payment provider. The token decides the outcome, so every branch of
/// the saga can be shown on demand. No real money or card data is involved.
/// </summary>
public sealed class SimulatedPaymentGateway(
    IOptions<PaymentGatewayOptions> options,
    ILogger<SimulatedPaymentGateway> logger) : IPaymentGateway
{
    public async Task<ChargeResult> ChargeAsync(
        Guid orderId,
        string paymentToken,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default)
    {
        var delay = paymentToken == "tok_timeout"
            ? options.Value.TimeoutMilliseconds
            : options.Value.LatencyMilliseconds;

        await Task.Delay(delay, cancellationToken);

        var result = paymentToken switch
        {
            "tok_success" => new ChargeResult(true),
            "tok_declined" => new ChargeResult(false, "Kartınız reddedildi."),
            "tok_insufficient" => new ChargeResult(false, "Kart limiti yetersiz."),
            "tok_timeout" => new ChargeResult(false, "Ödeme sağlayıcısı zamanında yanıt vermedi."),
            _ => new ChargeResult(false, "Geçersiz ödeme bilgisi.")
        };

        logger.LogInformation(
            "Simulated charge for order {OrderId}: {Amount} {Currency}, succeeded={Succeeded}.",
            orderId, amount, currency, result.Succeeded);

        return result;
    }

    public async Task RefundAsync(Guid orderId, decimal amount, CancellationToken cancellationToken = default)
    {
        await Task.Delay(options.Value.LatencyMilliseconds, cancellationToken);
        logger.LogInformation("Simulated refund for order {OrderId}: {Amount}.", orderId, amount);
    }
}
