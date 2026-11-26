using Microsoft.EntityFrameworkCore;
using PaymentService.Business.Abstractions;
using PaymentService.Business.Sagas;
using PaymentService.Infrastructure.ExternalServices;
using PaymentService.Infrastructure.Persistence;
using PaymentService.Infrastructure.Repositories;
using Ticketing.Shared.Auth;
using Ticketing.Shared.Hosting;
using Ticketing.Shared.Messaging;

const string ServiceName = "PaymentService";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(ServiceName);
builder.Services.AddTicketingAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("PaymentDb")
    ?? throw new InvalidOperationException("PaymentDb connection string is missing.");
builder.Services.AddDbContext<PaymentDbContext>(options => options.UseNpgsql(connectionString).QuietExpectedFailures());

builder.Services.AddOptions<PaymentGatewayOptions>()
    .Bind(builder.Configuration.GetSection(PaymentGatewayOptions.SectionName))
    .Validate(
        options => options.LatencyMilliseconds is >= 0 and <= 60000
            && options.TimeoutMilliseconds is >= 0 and <= 60000,
        "PaymentGateway delays must be between 0 and 60000 milliseconds.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPaymentGateway, SimulatedPaymentGateway>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();

builder.Services.AddScoped<IIntegrationEventHandler<ReservationLocked>, ReservationLockedHandler>();
builder.Services.AddScoped<IIntegrationEventHandler<ReservationRejected>, ReservationRejectedHandler>();
builder.Services.AddMessaging<PaymentDbContext>(
    builder.Configuration,
    Topology.Queues.Payment,
    subscriptions =>
    {
        subscriptions.Add<ReservationLocked>();
        subscriptions.Add<ReservationRejected>();
    });

var app = builder.Build();

app.UseServiceDefaults(ServiceName);

await app.MigrateDatabaseAsync<PaymentDbContext>();

app.Run();
