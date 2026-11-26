using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using Ticketing.Shared.Errors;

namespace EventService.Business.Concretes
{
    public sealed class MovieManager(
        IRepository<Movie> movies,
        IShowtimeRepository showtimes,
        TimeProvider timeProvider) : IMovieManager
    {
        public async Task<IReadOnlyList<MovieDto>> ListAsync(CancellationToken cancellationToken = default)
        {
            var entities = await movies.GetAllAsync(null, cancellationToken);
            return entities.OrderBy(x => x.Title).Select(x => x.ToDto()).ToList();
        }

        public async Task<MovieDto> GetAsync(Guid movieId, CancellationToken cancellationToken = default)
            => (await FindAsync(movieId, cancellationToken)).ToDto();

        public async Task<MovieDto> CreateAsync(SaveMovieDto dto, CancellationToken cancellationToken = default)
        {
            var movie = new Movie();
            Apply(movie, dto);

            await movies.AddAsync(movie, cancellationToken);
            await movies.SaveChangesAsync(cancellationToken);

            return movie.ToDto();
        }

        public async Task<MovieDto> UpdateAsync(
            Guid movieId,
            SaveMovieDto dto,
            CancellationToken cancellationToken = default)
        {
            var movie = await FindAsync(movieId, cancellationToken);
            Apply(movie, dto);

            movies.Update(movie);
            await movies.SaveChangesAsync(cancellationToken);

            return movie.ToDto();
        }

        public async Task DeleteAsync(Guid movieId, CancellationToken cancellationToken = default)
        {
            var movie = await FindAsync(movieId, cancellationToken);

            if (await showtimes.MovieHasUpcomingShowtimeAsync(
                    movieId, timeProvider.GetUtcNow(), cancellationToken))
            {
                throw new ConflictException("Gelecek seansı olan film silinemez.");
            }

            movies.Remove(movie);
            await movies.SaveChangesAsync(cancellationToken);
        }

        private async Task<Movie> FindAsync(Guid movieId, CancellationToken cancellationToken)
            => await movies.GetByIdAsync(movieId, null, cancellationToken)
                ?? throw new NotFoundException("Film bulunamadı.");

        private static void Apply(Movie movie, SaveMovieDto dto)
        {
            movie.Title = dto.Title.Trim();
            movie.Description = dto.Description.Trim();
            movie.Genre = dto.Genre.Trim();
            movie.Director = dto.Director.Trim();
            movie.DurationMinutes = dto.DurationMinutes;
            movie.ReleaseYear = dto.ReleaseYear;
            movie.AgeRating = dto.AgeRating.Trim();
            movie.PrimaryColor = dto.PrimaryColor;
            movie.SecondaryColor = dto.SecondaryColor;
            movie.PosterUrl = string.IsNullOrWhiteSpace(dto.PosterUrl) ? null : dto.PosterUrl;
        }
    }
}
