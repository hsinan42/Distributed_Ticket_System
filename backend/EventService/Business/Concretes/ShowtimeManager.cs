using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using EventService.Domain.Enums;
using Ticketing.Shared.Errors;

namespace EventService.Business.Concretes
{
    public sealed class ShowtimeManager(
        IShowtimeRepository showtimes,
        IRepository<Movie> movies,
        IRepository<Hall> halls,
        IEventRepository events,
        TimeProvider timeProvider) : IShowtimeManager
    {
        public Task<IReadOnlyList<ShowtimeDto>> ListAsync(
            Guid? movieId,
            DateTimeOffset? from,
            DateTimeOffset? to,
            CancellationToken cancellationToken = default)
        {
            var now = timeProvider.GetUtcNow();
            // Showtimes that already started cannot be booked, so they are never listed.
            var start = from is null || from.Value < now ? now : from.Value.ToUniversalTime();
            var end = to?.ToUniversalTime() ?? start.AddDays(14);

            return showtimes.ListAsync(movieId, start, end, cancellationToken);
        }

        public async Task<ShowtimeDetailDto> GetAsync(
            Guid showtimeId,
            CancellationToken cancellationToken = default)
        {
            var showtime = await showtimes.GetWithSeatsAsync(showtimeId, cancellationToken);

            if (showtime?.Movie is null || showtime.Hall is null || showtime.Status != EventStatus.Published)
                throw new NotFoundException("Seans bulunamadı.");

            var seats = showtime.Tickets
                .OrderBy(x => x.RowIndex)
                .ThenBy(x => x.SeatColumn)
                .Select(x => new SeatDto(
                    x.Id,
                    x.SeatNumber,
                    x.RowLabel,
                    x.RowIndex,
                    x.SeatColumn,
                    x.SeatType.ToString(),
                    x.Price))
                .ToList();

            return new ShowtimeDetailDto(
                showtime.Id,
                showtime.StartDate,
                showtime.StartDate > timeProvider.GetUtcNow(),
                showtime.Movie.ToDto(),
                showtime.Hall.ToDto(),
                seats);
        }

        public async Task<Guid> CreateAsync(
            CreateShowtimeDto dto,
            CancellationToken cancellationToken = default)
        {
            if (dto.StartsAt <= timeProvider.GetUtcNow())
                throw new BusinessValidationException("Seans başlangıcı gelecekte olmalı.");

            var movie = await movies.GetByIdAsync(dto.MovieId, null, cancellationToken)
                ?? throw new NotFoundException("Film bulunamadı.");
            var hall = await halls.GetByIdAsync(dto.HallId, null, cancellationToken)
                ?? throw new NotFoundException("Salon bulunamadı.");

            var showtime = Event.CreateShowtime(movie, hall, dto.StartsAt, dto.BasePrice);
            var hallFreeAt = Event.HallFreeAt(showtime.StartDate, movie.DurationMinutes);

            if (!await showtimes.TryScheduleAsync(showtime, hallFreeAt, cancellationToken))
                throw new ConflictException("Salon bu saat aralığında dolu.");

            return showtime.Id;
        }

        public async Task CancelAsync(Guid showtimeId, CancellationToken cancellationToken = default)
        {
            var showtime = await events.GetByIdAsync(showtimeId, x => x.MovieId != null, cancellationToken)
                ?? throw new NotFoundException("Seans bulunamadı.");

            showtime.Status = EventStatus.Cancelled;
            events.Update(showtime);
            await events.SaveChangesAsync(cancellationToken);
        }
    }
}
