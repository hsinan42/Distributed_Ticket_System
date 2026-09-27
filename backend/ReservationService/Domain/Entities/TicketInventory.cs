using ReservationService.Domain.Enums;

namespace ReservationService.Domain.Entities;

public class TicketInventory
{
    public Guid Id { get; private set; }
    public TicketAvailabilityStatus Status { get; private set; }
    public long Version { get; private set; }

    public TicketInventory(Guid ticketId)
    {
        if (ticketId == Guid.Empty)
            throw new ArgumentException("TicketId cannot be empty.", nameof(ticketId));

        Id = ticketId;
        Status = TicketAvailabilityStatus.Available;
        Version = 0;
    }
}
