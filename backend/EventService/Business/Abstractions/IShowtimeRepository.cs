using EventService.Domain.Entities;

namespace EventService.Business.Abstractions
{
    public interface IShowtimeRepository
    {
        /// <summary>Published showtimes in [from, to), with movie, hall and cheapest price.</summary>
        Task<IReadOnlyList<DTOs.ShowtimeDto>> ListAsync(
            Guid? movieId,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default);

        /// <summary>A showtime with its movie, hall and tickets, or null.</summary>
        Task<Event?> GetWithSeatsAsync(Guid showtimeId, CancellationToken cancellationToken = default);

        /// <param name="hallFreeAt">End of the window the new showtime keeps the hall busy.</param>
        /// <returns>False when the hall is already busy during that window.</returns>
        Task<bool> TryScheduleAsync(
            Event showtime,
            DateTimeOffset hallFreeAt,
            CancellationToken cancellationToken = default);

        Task<bool> HallHasShowtimeBetweenAsync(
            Guid hallId,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default);

        Task<bool> MovieHasUpcomingShowtimeAsync(
            Guid movieId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default);
    }
}
