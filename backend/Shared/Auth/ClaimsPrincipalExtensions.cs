using System.Security.Claims;
using Ticketing.Shared.Errors;

namespace Ticketing.Shared.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>User identity always comes from the validated token, never from the request body.</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
        => Guid.TryParse(principal.FindFirstValue("sub"), out var id) && id != Guid.Empty
            ? id
            : throw new UnauthorizedException("Oturum bilgisi geçersiz.");
}
