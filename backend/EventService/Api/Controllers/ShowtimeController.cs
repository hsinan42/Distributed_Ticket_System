using EventService.Api.Models;
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.Shared.Auth;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("api/showtimes")]
    public sealed class ShowtimeController(IShowtimeManager showtimes) : ControllerBase
    {
        [HttpGet]
        public async Task<ApiResult<IReadOnlyList<ShowtimeDto>>> List(
            [FromQuery] Guid? movieId,
            [FromQuery] DateTimeOffset? from,
            [FromQuery] DateTimeOffset? to,
            CancellationToken cancellationToken)
            => ApiResult<IReadOnlyList<ShowtimeDto>>.Success(
                await showtimes.ListAsync(movieId, from, to, cancellationToken));

        [HttpGet("{showtimeId:guid}")]
        public async Task<ApiResult<ShowtimeDetailDto>> Get(Guid showtimeId, CancellationToken cancellationToken)
            => ApiResult<ShowtimeDetailDto>.Success(await showtimes.GetAsync(showtimeId, cancellationToken));

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<IActionResult> Create(CreateShowtimeDto dto, CancellationToken cancellationToken)
        {
            var id = await showtimes.CreateAsync(dto, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, ApiResult<CreatedDto>.Success(new CreatedDto(id)));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{showtimeId:guid}")]
        public async Task<ApiResult> Cancel(Guid showtimeId, CancellationToken cancellationToken)
        {
            await showtimes.CancelAsync(showtimeId, cancellationToken);
            return ApiResult.Success();
        }
    }
}
