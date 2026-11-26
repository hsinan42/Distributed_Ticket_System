using ReservationService.Business;
using ReservationService.Infrastructure;
using ReservationService.Infrastructure.Persistence;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Hosting;

const string ServiceName = "ReservationService";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(ServiceName);
builder.Services.AddTicketingAuthentication(builder.Configuration);
builder.Services
    .AddBusiness(builder.Configuration)
    .AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseServiceDefaults(ServiceName);

await app.MigrateDatabaseAsync<ReservationDbContext>();

app.Run();
