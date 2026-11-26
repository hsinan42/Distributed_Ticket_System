using System.Threading.RateLimiting;
using IdentityService.Api.Controllers;
using IdentityService.Business.Abstractions;
using IdentityService.Business.Services;
using IdentityService.Infrastructure.Configuration;
using IdentityService.Infrastructure.Persistence;
using IdentityService.Infrastructure.Repositories;
using IdentityService.Infrastructure.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Hosting;

const string ServiceName = "IdentityService";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(ServiceName);
builder.Services.AddTicketingAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("IdentityDb")
    ?? throw new InvalidOperationException("IdentityDb connection string is missing.");
builder.Services.AddDbContext<IdentityDbContext>(options => options.UseNpgsql(connectionString).QuietExpectedFailures());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordService, PasswordService>();
builder.Services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<AuthService>();

// Slows down password guessing, counted per client address as reported by the gateway.
var permitsPerMinute = builder.Configuration.GetValue("RateLimit:CredentialsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthController.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1)
            }));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    // The service is only reachable through the gateway on the private Compose network.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseRouting();
app.UseRateLimiter();
app.UseServiceDefaults(ServiceName);

await app.MigrateDatabaseAsync<IdentityDbContext>();
await app.SeedAdminAsync();

app.Run();
