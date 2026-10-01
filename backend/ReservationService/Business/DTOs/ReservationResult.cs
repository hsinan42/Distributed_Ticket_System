using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationService.Business.DTOs
{
    public sealed record ReservationResult(
        Guid Id,
        Guid TicketId,
        Guid UserId,
        DateTimeOffset ExpiresAt,
        string Status
    );
}