using EventService.Business.DTOs;
using EventService.Domain.Entities;

namespace EventService.Business.Concretes
{
    internal static class CatalogMappings
    {
        public static ListEventDto ToListDto(this Event entity) => new()
        {
            Id = entity.Id,
            Name = entity.Name,
            Venue = entity.Venue,
            StartDate = entity.StartDate,
            Status = entity.Status,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt
        };

        public static GetByIdEventDto ToDetailDto(this Event entity) => new()
        {
            Id = entity.Id,
            Name = entity.Name,
            Venue = entity.Venue,
            StartDate = entity.StartDate,
            Status = entity.Status,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt
        };

        public static MovieDto ToDto(this Movie movie) => new(
            movie.Id,
            movie.Title,
            movie.Description,
            movie.Genre,
            movie.Director,
            movie.DurationMinutes,
            movie.ReleaseYear,
            movie.AgeRating,
            movie.PrimaryColor,
            movie.SecondaryColor,
            movie.PosterUrl);

        public static HallDto ToDto(this Hall hall) => new(
            hall.Id,
            hall.Name,
            hall.Format,
            hall.Rows,
            hall.SeatsPerRow,
            hall.AisleAfter,
            hall.VipRows,
            hall.Capacity);
    }
}
