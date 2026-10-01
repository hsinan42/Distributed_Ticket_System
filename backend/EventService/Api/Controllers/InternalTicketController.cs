using EventService.Business.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("internal/tickets")]
    public sealed class InternalTicketController : ControllerBase
    {
        private readonly IEventManager _eventManager;

        public InternalTicketController(IEventManager eventManager)
        {
            _eventManager = eventManager;
        }

        [HttpGet("{ticketId:guid}")]
        public async Task<IActionResult> Get(
            Guid ticketId,
            CancellationToken cancellationToken)
        {
            var ticket = await _eventManager.GetTicketForReservationAsync(
                ticketId, cancellationToken);

            return Ok(ticket);
        }
        
    }
}
