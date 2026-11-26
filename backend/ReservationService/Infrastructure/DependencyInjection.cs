using Ticketing.Shared.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Infrastructure.Configuration;
using ReservationService.Infrastructure.ExternalServices;
using ReservationService.Infrastructure.Persistence;
using ReservationService.Infrastructure.Realtime;
using ReservationService.Infrastructure.Repositories;
using ReservationService.Infrastructure.Workers;
using StackExchange.Redis;
using Ticketing.Shared.Messaging;

namespace ReservationService.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("ReservationDb")
                ?? throw new InvalidOperationException("ReservationDb connection string is missing.");

            services.AddDbContext<ReservationDbContext>(options =>
                options.UseNpgsql(connectionString).QuietExpectedFailures());

            services.AddScoped<IReservationRepository, ReservationRepository>();

            services.AddOptions<EventServiceOptions>()
                .Bind(configuration.GetSection(EventServiceOptions.SectionName))
                .Validate(
                    options =>
                        Uri.TryCreate(
                            options.BaseUrl, UriKind.Absolute, out var uri)
                        && (uri.Scheme == Uri.UriSchemeHttp
                            || uri.Scheme == Uri.UriSchemeHttps),
                    "EventService:BaseUrl must be a valid HTTP address.")
                .ValidateOnStart();

            services.AddHttpClient<IEventCatalogClient, EventCatalogHttpClient>(
                (provider, client) =>
                {
                    var options = provider
                        .GetRequiredService<IOptions<EventServiceOptions>>()
                        .Value;

                    client.BaseAddress = new Uri(options.BaseUrl);
                    client.Timeout = TimeSpan.FromSeconds(5);
                });

            services.AddOptions<ReservationExpirationOptions>()
                .Bind(configuration.GetSection(
                    ReservationExpirationOptions.SectionName))
                .Validate(
                    options => options.PollIntervalSeconds is >= 1 and <= 3600,
                    "PollIntervalSeconds must be between 1 and 3600.")
                .Validate(
                    options => options.BatchSize is >= 1 and <= 1000,
                    "BatchSize must be between 1 and 1000.")
                .ValidateOnStart();

            services.AddHostedService<ReservationExpirationWorker>();
            services.AddSeatRealtime(configuration);
            services.AddMessaging<ReservationDbContext>(
                configuration,
                Topology.Queues.Reservation,
                subscriptions =>
                {
                    subscriptions.Add<OrderCreated>();
                    subscriptions.Add<PaymentSucceeded>();
                    subscriptions.Add<PaymentFailed>();
                });

            return services;
        }

        private static void AddSeatRealtime(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddSingleton<SeatChangeHub>();
            services.AddSingleton<ISeatChangeFeed>(provider => provider.GetRequiredService<SeatChangeHub>());

            var redisAddress = configuration["Redis:ConnectionString"];

            if (string.IsNullOrWhiteSpace(redisAddress))
            {
                services.AddSingleton<ISeatGate, OpenSeatGate>();
                services.AddSingleton<ISeatNotifier, LocalSeatNotifier>();
                return;
            }

            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var options = ConfigurationOptions.Parse(redisAddress);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 2000;
                options.AsyncTimeout = 1000;
                // Fail fast while disconnected instead of queueing commands.
                options.BacklogPolicy = BacklogPolicy.FailFast;
                return ConnectionMultiplexer.Connect(options);
            });
            services.AddSingleton<ISeatGate, RedisSeatGate>();
            services.AddSingleton<ISeatNotifier, RedisSeatNotifier>();
            services.AddHostedService<RedisSeatSubscriber>();
        }
    }
}
