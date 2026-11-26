namespace ReservationService.Infrastructure.Configuration
{
    public sealed class EventServiceOptions
    {
        public const string SectionName = "EventService";

        public string BaseUrl { get; init; } = string.Empty;
    }
}