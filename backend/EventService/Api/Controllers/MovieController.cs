using EventService.Api.Models;
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.Shared.Auth;

namespace EventService.Api.Controllers
{
    [ApiController]
    [Route("api/movies")]
    public sealed class MovieController(IMovieManager movies) : ControllerBase
    {
        [HttpGet]
        public async Task<ApiResult<IReadOnlyList<MovieDto>>> List(CancellationToken cancellationToken)
            => ApiResult<IReadOnlyList<MovieDto>>.Success(await movies.ListAsync(cancellationToken));

        [HttpGet("{movieId:guid}")]
        public async Task<ApiResult<MovieDto>> Get(Guid movieId, CancellationToken cancellationToken)
            => ApiResult<MovieDto>.Success(await movies.GetAsync(movieId, cancellationToken));

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<IActionResult> Create(SaveMovieDto dto, CancellationToken cancellationToken)
        {
            var movie = await movies.CreateAsync(dto, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, ApiResult<MovieDto>.Success(movie));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPut("{movieId:guid}")]
        public async Task<ApiResult<MovieDto>> Update(
            Guid movieId,
            SaveMovieDto dto,
            CancellationToken cancellationToken)
            => ApiResult<MovieDto>.Success(await movies.UpdateAsync(movieId, dto, cancellationToken));

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{movieId:guid}")]
        public async Task<ApiResult> Delete(Guid movieId, CancellationToken cancellationToken)
        {
            await movies.DeleteAsync(movieId, cancellationToken);
            return ApiResult.Success();
        }
    }
}
