namespace ReservationService.Business.Configurations
{
    public sealed class ReservationOptions
    {
        public const string SectionName = "Reservation";

        public int LifetimeSeconds { get; init; } = 600;
    }
}