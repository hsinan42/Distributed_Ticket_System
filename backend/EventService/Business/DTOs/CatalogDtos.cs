using System.ComponentModel.DataAnnotations;

namespace EventService.Business.DTOs
{
    public sealed record MovieDto(
        Guid Id,
        string Title,
        string Description,
        string Genre,
        string Director,
        int DurationMinutes,
        int ReleaseYear,
        string AgeRating,
        string PrimaryColor,
        string SecondaryColor,
        string? PosterUrl);

    public sealed record SaveMovieDto(
        [Required, StringLength(200)] string Title,
        [Required, StringLength(2000)] string Description,
        [Required, StringLength(80)] string Genre,
        [Required, StringLength(120)] string Director,
        [Range(1, 600)] int DurationMinutes,
        [Range(1888, 2100)] int ReleaseYear,
        [Required, StringLength(10)] string AgeRating,
        [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string PrimaryColor,
        [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string SecondaryColor,
        [Url, StringLength(500)] string? PosterUrl);

    public sealed record HallDto(
        Guid Id,
        string Name,
        string Format,
        int Rows,
        int SeatsPerRow,
        int[] AisleAfter,
        int VipRows,
        int Capacity);

    public sealed record CreateHallDto(
        [Required, StringLength(200)] string Name,
        [Required, StringLength(40)] string Format,
        [Range(1, 26)] int Rows,
        [Range(1, 40)] int SeatsPerRow,
        [Required] int[] AisleAfter,
        [Range(0, 26)] int VipRows);

    public sealed record ShowtimeDto(
        Guid Id,
        Guid MovieId,
        string MovieTitle,
        Guid HallId,
        string HallName,
        string HallFormat,
        DateTimeOffset StartsAt,
        decimal MinPrice);

    public sealed record SeatDto(
        Guid TicketId,
        string Label,
        string Row,
        int RowIndex,
        int Column,
        string Type,
        decimal Price);

    public sealed record ShowtimeDetailDto(
        Guid Id,
        DateTimeOffset StartsAt,
        bool CanReserve,
        MovieDto Movie,
        HallDto Hall,
        IReadOnlyList<SeatDto> Seats);

    public sealed record CreateShowtimeDto(
        Guid MovieId,
        Guid HallId,
        DateTimeOffset StartsAt,
        [Range(1, 100000)] decimal BasePrice);

    /// <summary>Internal contract: what other services need to know about a ticket.</summary>
    public sealed record TicketDetailsDto(
        Guid TicketId,
        Guid EventId,
        bool CanReserve,
        string SeatLabel,
        decimal Price,
        string Title,
        string Venue,
        DateTimeOffset StartsAt);

    public sealed record TicketLookupDto(
        [Required, MinLength(1), MaxLength(50)] Guid[] TicketIds);
}
