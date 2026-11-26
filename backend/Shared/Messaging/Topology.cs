namespace Ticketing.Shared.Messaging;

/// <summary>
/// Every service declares the whole topology before publishing, so a message cannot be
/// dropped just because its consumer has not started yet.
/// </summary>
public static class Topology
{
    public const string Exchange = "ticketing.events";

    public static class Queues
    {
        public const string Reservation = "reservation-service";
        public const string Order = "order-service";
        public const string Payment = "payment-service";
    }

    public static readonly IReadOnlyDictionary<string, string[]> Bindings =
        new Dictionary<string, string[]>
        {
            [Queues.Reservation] =
            [
                nameof(OrderCreated), nameof(PaymentSucceeded), nameof(PaymentFailed)
            ],
            [Queues.Payment] =
            [
                nameof(ReservationLocked), nameof(ReservationRejected)
            ],
            [Queues.Order] =
            [
                nameof(PaymentFailed), nameof(ReservationConfirmed),
                nameof(ReservationRejected), nameof(PaymentRefunded)
            ]
        };

    public static string RetryQueue(string queue) => $"{queue}.retry";

    public static string DeadQueue(string queue) => $"{queue}.dead";
}
