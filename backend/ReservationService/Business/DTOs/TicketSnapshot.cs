using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationService.Business.DTOs
{
    public sealed record TicketSnapshot(
        Guid TicketId,
        Guid EventId,
        bool CanReserve
    );
}