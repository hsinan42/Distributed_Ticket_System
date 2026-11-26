namespace Ticketing.Shared.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "ticketing-identity";
    public string Audience { get; init; } = "ticketing";
    public string SigningKey { get; init; } = string.Empty;
    public int LifetimeMinutes { get; init; } = 480;
}
