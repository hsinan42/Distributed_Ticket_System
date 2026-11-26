using Microsoft.AspNetCore.Mvc;
using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;

namespace ReservationService.Api.Controllers
{
    /// <summary>Service-to-service endpoints. The gateway blocks every /internal/ path.</summary>
    [ApiController]
    [Route("internal/holds")]
    public sealed class InternalHoldController(IReservationManager reservations) : ControllerBase
    {
        [HttpGet("{holdId:guid}")]
        public async Task<HoldDto> Get(Guid holdId, CancellationToken cancellationToken)
            => await reservations.GetHoldAsync(holdId, userId: null, cancellationToken);
    }
}
