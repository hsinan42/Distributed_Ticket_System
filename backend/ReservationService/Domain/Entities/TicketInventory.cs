using ReservationService.Domain.Enums;

namespace ReservationService.Domain.Entities;

public class TicketInventory : BaseEntity
{
    public TicketAvailabilityStatus Status { get; set; } = TicketAvailabilityStatus.Available;
    public long Version { get; set; }

}
