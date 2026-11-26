using System.ComponentModel.DataAnnotations;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;

namespace ReservationService.Business.DTOs
{
    public sealed record CreateHoldRequest(
        [Required, MinLength(1), MaxLength(20)] Guid[] TicketIds);

    public sealed record HoldItemDto(Guid ReservationId, Guid TicketId);

    public sealed record HoldDto(
        Guid HoldId,
        Guid EventId,
        Guid UserId,
        DateTimeOffset ExpiresAt,
        string Status,
        Guid? OrderId,
        IReadOnlyList<HoldItemDto> Items)
    {
        /// <param name="reservations">All rows of one hold; must not be empty.</param>
        public static HoldDto From(IReadOnlyList<Reservation> reservations, DateTimeOffset now)
        {
            var first = reservations[0];

            // A due but not yet swept reservation is already reported as expired.
            var status = first.Status == ReservationStatus.Pending && first.ExpiresAt <= now
                ? ReservationStatus.Expired
                : first.Status;

            return new HoldDto(
                first.HoldId,
                first.EventId,
                first.UserId,
                first.ExpiresAt,
                status.ToString(),
                first.OrderId,
                reservations.Select(x => new HoldItemDto(x.Id, x.TicketId)).ToList());
        }
    }

    /// <summary>A seat that cannot currently be picked: "held" or "sold".</summary>
    public sealed record SeatStateDto(Guid TicketId, string Status);

    public static class SeatStates
    {
        public const string Available = "available";
        public const string Held = "held";
        public const string Sold = "sold";
    }
}
