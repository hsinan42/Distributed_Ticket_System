using EventService.Business;
using EventService.Infrastructure;
using EventService.Infrastructure.Persistence;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Hosting;

const string ServiceName = "EventService";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(ServiceName);
builder.Services.AddTicketingAuthentication(builder.Configuration);
builder.Services
    .AddBusiness()
    .AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseServiceDefaults(ServiceName);

await app.MigrateDatabaseAsync<EventDbContext>();

app.Run();
