using EventService.Api.Models;
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("api/events")]
    public sealed class EventController : ControllerBase
    {
        private readonly IEventManager _eventManager;

        public EventController(IEventManager eventManager)
        {
            _eventManager = eventManager;
        }

        [HttpPost("create")]
        public async Task<IActionResult> CreateEvent([FromBody] CreateEventDto createEventDto, CancellationToken cancellationToken = default)
        {
            await _eventManager.CreateEventAsync(createEventDto, cancellationToken);
            return StatusCode(201, ApiResult.Success());
        }

        [HttpPut("update")]
        public async Task<IActionResult> UpdateEvent([FromBody] UpdateEventDto updateEventDto, CancellationToken cancellationToken = default)
        {
            await _eventManager.UpdateEventAsync(updateEventDto, cancellationToken);
            return Ok(ApiResult.Success());
        }

        [HttpGet("{eventId:guid}")]
        public async Task<IActionResult> GetEventById(Guid eventId, CancellationToken cancellationToken = default)
        {
            var eventDto = await _eventManager.GetEventByIdAsync(eventId, cancellationToken);
            return Ok(ApiResult<GetByIdEventDto>.Success(eventDto));
        }

        [HttpGet]
        public async Task<IActionResult> GetAllEvents(CancellationToken cancellationToken = default)
        {
            var events = await _eventManager.GetAllEventsAsync(cancellationToken);
            return Ok(ApiResult<ICollection<ListEventDto>>.Success(events));
        }

        [HttpGet("{eventId:guid}/tickets")]
        public async Task<IActionResult> ListTicketsByEvent(Guid eventId, CancellationToken cancellationToken = default)
        {
            var tickets = await _eventManager.ListTicketsByEvent(eventId, cancellationToken);
            return Ok(ApiResult<ICollection<ListTicketDto>>.Success(tickets));
        }

        [HttpDelete("delete/{eventId:guid}")]
        public async Task<IActionResult> DeleteEvent(Guid eventId, CancellationToken cancellationToken = default)
        {
            await _eventManager.DeleteEventAsync(eventId, cancellationToken);
            return Ok(ApiResult.Success());
        }
    }
}