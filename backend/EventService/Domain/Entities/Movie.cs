namespace EventService.Domain.Entities
{
    public class Movie : BaseEntity
    {
        public string Title { get; set; } = null!;
        public string Description { get; set; } = null!;
        public string Genre { get; set; } = null!;
        public string Director { get; set; } = null!;
        public int DurationMinutes { get; set; }
        public int ReleaseYear { get; set; }
        public string AgeRating { get; set; } = null!;

        /// <summary>Two colors the UI uses to draw a poster when no image is set.</summary>
        public string PrimaryColor { get; set; } = null!;
        public string SecondaryColor { get; set; } = null!;
        public string? PosterUrl { get; set; }
    }
}
