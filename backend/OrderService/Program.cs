using Microsoft.EntityFrameworkCore;
using OrderService.Business.Abstractions;
using OrderService.Business.Sagas;
using OrderService.Business.Services;
using OrderService.Infrastructure.ExternalServices;
using OrderService.Infrastructure.Persistence;
using OrderService.Infrastructure.Repositories;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Hosting;
using Ticketing.Shared.Messaging;

const string ServiceName = "OrderService";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(ServiceName);
builder.Services.AddTicketingAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("OrderDb")
    ?? throw new InvalidOperationException("OrderDb connection string is missing.");
builder.Services.AddDbContext<OrderDbContext>(options => options.UseNpgsql(connectionString).QuietExpectedFailures());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<OrderManager>();

builder.Services.AddHttpClient<IReservationClient, ReservationHttpClient>(
    client => ConfigureClient(client, "ReservationService:BaseUrl"));
builder.Services.AddHttpClient<ICatalogClient, CatalogHttpClient>(
    client => ConfigureClient(client, "EventService:BaseUrl"));

builder.Services.AddScoped<IIntegrationEventHandler<ReservationConfirmed>, ReservationConfirmedHandler>();
builder.Services.AddScoped<IIntegrationEventHandler<ReservationRejected>, ReservationRejectedHandler>();
builder.Services.AddScoped<IIntegrationEventHandler<PaymentFailed>, PaymentFailedHandler>();
builder.Services.AddScoped<IIntegrationEventHandler<PaymentRefunded>, PaymentRefundedHandler>();
builder.Services.AddMessaging<OrderDbContext>(
    builder.Configuration,
    Topology.Queues.Order,
    subscriptions =>
    {
        subscriptions.Add<ReservationConfirmed>();
        subscriptions.Add<ReservationRejected>();
        subscriptions.Add<PaymentFailed>();
        subscriptions.Add<PaymentRefunded>();
    });

var app = builder.Build();

app.UseServiceDefaults(ServiceName);

await app.MigrateDatabaseAsync<OrderDbContext>();

app.Run();

void ConfigureClient(HttpClient client, string key)
{
    var address = builder.Configuration[key]
        ?? throw new InvalidOperationException($"{key} is missing.");

    client.BaseAddress = new Uri(address);
    client.Timeout = TimeSpan.FromSeconds(5);
}
