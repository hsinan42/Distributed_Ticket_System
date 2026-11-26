using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using Ticketing.Shared.Auth;

namespace ReservationService.Api.Controllers
{
    [ApiController]
    [Route("api/reservations")]
    public class ReservationController : ControllerBase
    {
        private readonly IReservationManager _reservationManager;

        public ReservationController(IReservationManager reservationManager)
        {
            _reservationManager = reservationManager;
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Create(
            CreateHoldRequest request,
            CancellationToken cancellationToken)
        {
            var hold = await _reservationManager.CreateHoldAsync(
                request.TicketIds,
                User.GetUserId(),
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, hold);
        }

        [Authorize]
        [HttpGet("{holdId:guid}")]
        public async Task<HoldDto> Get(Guid holdId, CancellationToken cancellationToken)
            => await _reservationManager.GetHoldAsync(holdId, User.GetUserId(), cancellationToken);

        /// <summary>The caller's unfinished selection for an event, or 204.</summary>
        [Authorize]
        [HttpGet("active")]
        public async Task<ActionResult<HoldDto>> GetActive(
            [FromQuery] Guid eventId,
            CancellationToken cancellationToken)
        {
            var hold = await _reservationManager.GetActiveHoldAsync(
                User.GetUserId(), eventId, cancellationToken);

            return hold is null ? NoContent() : hold;
        }

        [Authorize]
        [HttpDelete("{holdId:guid}")]
        public async Task<IActionResult> Cancel(Guid holdId, CancellationToken cancellationToken)
        {
            await _reservationManager.CancelHoldAsync(holdId, User.GetUserId(), cancellationToken);
            return NoContent();
        }

        [HttpGet("events/{eventId:guid}/seats")]
        public async Task<IReadOnlyList<SeatStateDto>> Seats(Guid eventId, CancellationToken cancellationToken)
            => await _reservationManager.ListSeatStatesAsync(eventId, cancellationToken);

        /// <summary>
        /// Server-sent events with seat changes. Subscribe first, then fetch the seat list:
        /// changes made in between are not lost.
        /// </summary>
        [HttpGet("events/{eventId:guid}/stream")]
        public IResult Stream(
            Guid eventId,
            [FromServices] ISeatChangeFeed feed,
            [FromServices] IHostApplicationLifetime lifetime,
            CancellationToken cancellationToken)
        {
            Response.Headers["X-Accel-Buffering"] = "no";

            return TypedResults.ServerSentEvents(
                ReadChanges(eventId, feed, lifetime.ApplicationStopping, cancellationToken));
        }

        private static async IAsyncEnumerable<SseItem<IReadOnlyList<SeatStateDto>>> ReadChanges(
            Guid eventId,
            ISeatChangeFeed feed,
            CancellationToken stopping,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var heartbeat = TimeSpan.FromSeconds(15);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stopping);
            using var subscription = feed.Subscribe(eventId);

            yield return new SseItem<IReadOnlyList<SeatStateDto>>([], "ready");

            while (!linked.IsCancellationRequested)
            {
                SseItem<IReadOnlyList<SeatStateDto>> item;

                try
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
                    idle.CancelAfter(heartbeat);

                    var change = await subscription.Reader.ReadAsync(idle.Token);
                    item = new(change.Changes, "seats");
                }
                catch (OperationCanceledException) when (!linked.IsCancellationRequested)
                {
                    // Keeps proxies from closing a quiet connection.
                    item = new([], "ping");
                }
                catch (OperationCanceledException)
                {
                    yield break;
                }

                yield return item;
            }
        }
    }
}
