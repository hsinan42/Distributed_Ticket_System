using EventService.Api.Models;
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EventController : ControllerBase
    {
        private readonly IEventManager _eventManager;

        public EventController(IEventManager eventManager)
        {
            _eventManager = eventManager;
        }

        [HttpPost]
        public async Task<IActionResult> CreateEvent([FromBody] CreateEventDto createEventDto)
        {
            await _eventManager.CreateEventAsync(createEventDto);
            return Ok(ApiResult.Success());
        }

        [HttpPut]
        public async Task<IActionResult> UpdateEvent([FromBody] UpdateEventDto updateEventDto)
        {
            await _eventManager.UpdateEventAsync(updateEventDto);
            return Ok(ApiResult.Success());
        }

        [HttpGet("get/{eventId:guid}")]
        public async Task<IActionResult> GetEventById(Guid eventId)
        {
            var eventDto = await _eventManager.GetEventByIdAsync(eventId);
            return Ok(ApiResult<GetByIdEventDto>.Success(eventDto));
        }

        [HttpGet("get-all")]
        public async Task<IActionResult> GetAllEvents()
        {
            var events = await _eventManager.GetAllEventsAsync();
            return Ok(ApiResult<ICollection<ListEventDto>>.Success(events));
        }
    }
}