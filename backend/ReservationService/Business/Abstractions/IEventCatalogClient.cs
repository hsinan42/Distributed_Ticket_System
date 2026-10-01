using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    public interface IEventCatalogClient
    {
        Task<TicketSnapshot> GetTicketAsync(
            Guid ticketId,
            CancellationToken cancellationToken = default);
    }
}