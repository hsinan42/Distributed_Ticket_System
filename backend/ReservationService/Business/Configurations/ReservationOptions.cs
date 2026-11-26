namespace ReservationService.Business.Configurations
{
    public sealed class ReservationOptions
    {
        public const string SectionName = "Reservation";

        public int LifetimeSeconds { get; init; } = 600;

        public int MaxSeatsPerHold { get; init; } = 6;

        /// <summary>How long seats stay pinned to an order while it is being paid.</summary>
        public int PaymentWindowSeconds { get; init; } = 120;
    }
}
