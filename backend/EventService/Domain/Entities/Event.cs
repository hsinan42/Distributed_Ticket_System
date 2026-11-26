using EventService.Domain.Enums;

namespace EventService.Domain.Entities
{
    /// <summary>
    /// A sellable event. In the cinema domain this is a showtime: one movie in one hall at one time.
    /// </summary>
    public class Event : BaseEntity
    {
        public const decimal VipPriceMultiplier = 1.4m;

        /// <summary>Time a hall stays busy after a movie, for leaving and cleaning.</summary>
        public static readonly TimeSpan Turnaround = TimeSpan.FromMinutes(15);

        /// <summary>When the hall is free again after a showtime that starts at the given time.</summary>
        public static DateTimeOffset HallFreeAt(DateTimeOffset startsAt, int movieMinutes)
            => startsAt.AddMinutes(movieMinutes) + Turnaround;

        public string Name { get; set; } = null!;
        public string Venue { get; set; } = null!;
        public DateTimeOffset StartDate { get; set; }
        public EventStatus Status { get; set; } = EventStatus.Draft;
        public Guid? MovieId { get; set; }
        public Movie? Movie { get; set; }
        public Guid? HallId { get; set; }
        public Hall? Hall { get; set; }
        public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

        public static Event CreateShowtime(
            Movie movie,
            Hall hall,
            DateTimeOffset startDate,
            decimal basePrice)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(basePrice);

            var showtime = new Event
            {
                Name = movie.Title,
                Venue = hall.Name,
                StartDate = startDate.ToUniversalTime(),
                Status = EventStatus.Published,
                MovieId = movie.Id,
                HallId = hall.Id
            };

            foreach (var seat in hall.GenerateSeats())
            {
                showtime.Tickets.Add(new Ticket
                {
                    EventId = showtime.Id,
                    SeatNumber = seat.Label,
                    RowLabel = seat.Row,
                    RowIndex = seat.RowIndex,
                    SeatColumn = seat.Column,
                    SeatType = seat.Type,
                    Price = seat.Type == SeatType.Vip
                        ? Math.Round(basePrice * VipPriceMultiplier, 2)
                        : basePrice
                });
            }

            return showtime;
        }
    }
}
