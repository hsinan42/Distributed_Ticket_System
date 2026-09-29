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
    }
}