using ReservationService.Domain.Enums;

namespace ReservationService.Domain.Entities;

public class TicketInventory : BaseEntity
{
    public Guid TicketId { get; private set; }
    public TicketAvailabilityStatus Status { get; private set; } = TicketAvailabilityStatus.Available;
    public long Version { get; private set; }

    private TicketInventory() { }

    public TicketInventory(Guid ticketId)
    {
        if (ticketId == Guid.Empty)
        {
            throw new ArgumentException("TicketId cannot be empty.", nameof(ticketId));
        }

        TicketId = ticketId;
    }

    public bool TryReserve()
    {
        if (IsDeleted || Status != TicketAvailabilityStatus.Available)
            return false;

        Status = TicketAvailabilityStatus.Reserved;
        Version++;
        UpdateTimestamp();

        return true;
    }

    public bool TrySell()
    {
        if (IsDeleted || Status != TicketAvailabilityStatus.Reserved)
            return false;

        Status = TicketAvailabilityStatus.Sold;
        Version++;
        UpdateTimestamp();

        return true;
    }

    public bool TryRelease()
    {
        if (IsDeleted || Status != TicketAvailabilityStatus.Reserved)
            return false;

        Status = TicketAvailabilityStatus.Available;
        Version++;
        UpdateTimestamp();

        return true;
    }

}
