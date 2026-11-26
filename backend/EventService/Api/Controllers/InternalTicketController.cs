using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace EventService.Api.Controllers
{
    /// <summary>Service-to-service endpoints. The gateway blocks every /internal/ path.</summary>
    [ApiController]
    [Route("internal/tickets")]
    public sealed class InternalTicketController : ControllerBase
    {
        private readonly IEventManager _eventManager;

        public InternalTicketController(IEventManager eventManager)
        {
            _eventManager = eventManager;
        }

        [HttpPost("lookup")]
        public async Task<IActionResult> Lookup(
            TicketLookupDto request,
            CancellationToken cancellationToken)
        {
            var tickets = await _eventManager.LookupTicketsAsync(
                request.TicketIds, cancellationToken);

            return Ok(tickets);
        }
    }
}
