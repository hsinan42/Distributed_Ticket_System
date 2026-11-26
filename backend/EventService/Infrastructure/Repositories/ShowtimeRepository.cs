using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using EventService.Domain.Enums;
using EventService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventService.Infrastructure.Repositories
{
    public sealed class ShowtimeRepository(EventDbContext context) : IShowtimeRepository
    {
        /// <summary>No movie is longer than this, which bounds the overlap search.</summary>
        private static readonly TimeSpan LongestOccupancy = TimeSpan.FromHours(11);

        public async Task<IReadOnlyList<ShowtimeDto>> ListAsync(
            Guid? movieId,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default)
        {
            return await context.Events
                .AsNoTracking()
                .Where(x => !x.IsDeleted
                    && x.Status == EventStatus.Published
                    && x.Movie != null && !x.Movie.IsDeleted
                    && x.Hall != null
                    && x.StartDate >= from && x.StartDate < to
                    && (movieId == null || x.MovieId == movieId))
                .OrderBy(x => x.StartDate)
                .ThenBy(x => x.Venue)
                .Select(x => new ShowtimeDto(
                    x.Id,
                    x.Movie!.Id,
                    x.Movie.Title,
                    x.Hall!.Id,
                    x.Hall.Name,
                    x.Hall.Format,
                    x.StartDate,
                    x.Tickets.Min(t => t.Price)))
                .ToListAsync(cancellationToken);
        }

        public Task<Event?> GetWithSeatsAsync(Guid showtimeId, CancellationToken cancellationToken = default)
            => context.Events
                .AsNoTracking()
                .Include(x => x.Movie)
                .Include(x => x.Hall)
                .Include(x => x.Tickets.Where(t => !t.IsDeleted))
                .SingleOrDefaultAsync(x => x.Id == showtimeId && !x.IsDeleted, cancellationToken);

        public async Task<bool> TryScheduleAsync(
            Event showtime,
            DateTimeOffset hallFreeAt,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            // Serializes scheduling per hall, so two requests cannot both see a free slot.
            var hallKey = showtime.HallId!.Value.ToString();
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({hallKey}, 0))", cancellationToken);

            var start = showtime.StartDate;
            var earliest = start - LongestOccupancy;

            var neighbours = await context.Events
                .AsNoTracking()
                .Where(x => !x.IsDeleted
                    && x.HallId == showtime.HallId
                    && x.Status != EventStatus.Cancelled
                    && x.StartDate > earliest && x.StartDate < hallFreeAt)
                .Select(x => new { x.StartDate, Duration = x.Movie!.DurationMinutes })
                .ToListAsync(cancellationToken);

            if (neighbours.Any(x => Event.HallFreeAt(x.StartDate, x.Duration) > start))
                return false;

            context.Events.Add(showtime);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        }

        public Task<bool> HallHasShowtimeBetweenAsync(
            Guid hallId,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default)
            => context.Events.AnyAsync(
                x => !x.IsDeleted && x.HallId == hallId && x.StartDate >= from && x.StartDate < to,
                cancellationToken);

        public Task<bool> MovieHasUpcomingShowtimeAsync(
            Guid movieId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
            => context.Events.AnyAsync(
                x => !x.IsDeleted
                    && x.MovieId == movieId
                    && x.Status != EventStatus.Cancelled
                    && x.StartDate > now,
                cancellationToken);
    }
}
