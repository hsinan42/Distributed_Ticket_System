using EventService.Api.Models;
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.Shared.Auth;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("api/halls")]
    public sealed class HallController(IHallManager halls) : ControllerBase
    {
        [HttpGet]
        public async Task<ApiResult<IReadOnlyList<HallDto>>> List(CancellationToken cancellationToken)
            => ApiResult<IReadOnlyList<HallDto>>.Success(await halls.ListAsync(cancellationToken));

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<IActionResult> Create(CreateHallDto dto, CancellationToken cancellationToken)
        {
            var hall = await halls.CreateAsync(dto, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, ApiResult<HallDto>.Success(hall));
        }
    }
}
