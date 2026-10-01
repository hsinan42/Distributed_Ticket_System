using Microsoft.AspNetCore.Mvc;
using ReservationService.Api.Contracts;
using ReservationService.Business.Abstractions;

namespace ReservationService.Api.Controllers
{
    [ApiController]
    [Route("api/reservations")]
    public class ReservationController : ControllerBase
    {
        private readonly IReservationManager _reservationManager;
        private readonly IHostEnvironment _hostEnvironment;

        public ReservationController(IReservationManager reservationManager, IHostEnvironment hostEnvironment)
        {
            _reservationManager = reservationManager;
            _hostEnvironment = hostEnvironment;
        }

        [HttpPost]
        public async Task<IActionResult> Create(
            CreateReservationRequest request,
            CancellationToken cancellationToken)
        {
            if (!_hostEnvironment.IsDevelopment())
            {
                return Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    detail: "This endpoint is only available in development environment.");
            }

            var result = await _reservationManager.CreateAsync(
                request.TicketId,
                request.UserId,
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, result);
        }
        
    }
}