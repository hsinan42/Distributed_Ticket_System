using EventService.Business.DTOs;

namespace EventService.Business.Abstractions
{
    public interface IMovieManager
    {
        Task<IReadOnlyList<MovieDto>> ListAsync(CancellationToken cancellationToken = default);
        Task<MovieDto> GetAsync(Guid movieId, CancellationToken cancellationToken = default);
        Task<MovieDto> CreateAsync(SaveMovieDto dto, CancellationToken cancellationToken = default);
        Task<MovieDto> UpdateAsync(Guid movieId, SaveMovieDto dto, CancellationToken cancellationToken = default);
        Task DeleteAsync(Guid movieId, CancellationToken cancellationToken = default);
    }

    public interface IHallManager
    {
        Task<IReadOnlyList<HallDto>> ListAsync(CancellationToken cancellationToken = default);
        Task<HallDto> CreateAsync(CreateHallDto dto, CancellationToken cancellationToken = default);
    }

    public interface IShowtimeManager
    {
        Task<IReadOnlyList<ShowtimeDto>> ListAsync(
            Guid? movieId,
            DateTimeOffset? from,
            DateTimeOffset? to,
            CancellationToken cancellationToken = default);

        Task<ShowtimeDetailDto> GetAsync(Guid showtimeId, CancellationToken cancellationToken = default);
        Task<Guid> CreateAsync(CreateShowtimeDto dto, CancellationToken cancellationToken = default);
        Task CancelAsync(Guid showtimeId, CancellationToken cancellationToken = default);
    }
}
