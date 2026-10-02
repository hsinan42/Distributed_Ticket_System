namespace ReservationService.Infrastructure.Configuration
{
    public sealed class ReservationExpirationOptions
    {
        public const string SectionName = "ReservationExpiration";

        public int PollIntervalSeconds { get; init; } = 5;
        public int BatchSize { get; init; } = 100;
    }
}