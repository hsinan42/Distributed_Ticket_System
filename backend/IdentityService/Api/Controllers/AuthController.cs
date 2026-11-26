using IdentityService.Business.DTOs;
using IdentityService.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ticketing.Shared.Auth;

namespace IdentityService.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    public const string RateLimitPolicy = "credentials";

    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await auth.RegisterAsync(request, cancellationToken));

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<AuthResult> Login(LoginRequest request, CancellationToken cancellationToken)
        => await auth.LoginAsync(request, cancellationToken);

    [Authorize]
    [HttpGet("me")]
    public async Task<UserDto> Me(CancellationToken cancellationToken)
        => await auth.GetAsync(User.GetUserId(), cancellationToken);
}
