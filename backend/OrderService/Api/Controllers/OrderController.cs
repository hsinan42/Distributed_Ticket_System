using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Business.DTOs;
using OrderService.Business.Services;
using Ticketing.Shared.Auth;

namespace OrderService.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/orders")]
public sealed class OrderController(OrderManager orders) : ControllerBase
{
    /// <summary>
    /// Starts payment for a seat hold. Answers 202 with a pending order; poll the order for the
    /// result. Repeating the request with the same Idempotency-Key returns the first answer.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var response = await orders.CreateAsync(
            User.GetUserId(), idempotencyKey, request, cancellationToken);

        if (response.Replayed)
            Response.Headers["Idempotent-Replayed"] = "true";

        return new ContentResult
        {
            StatusCode = response.StatusCode,
            ContentType = "application/json; charset=utf-8",
            Content = response.Body
        };
    }

    [HttpGet("{orderId:guid}")]
    public async Task<OrderDto> Get(Guid orderId, CancellationToken cancellationToken)
        => await orders.GetAsync(orderId, User.GetUserId(), cancellationToken);

    [HttpGet]
    public async Task<IReadOnlyList<OrderDto>> List(CancellationToken cancellationToken)
        => await orders.ListAsync(User.GetUserId(), cancellationToken);
}
