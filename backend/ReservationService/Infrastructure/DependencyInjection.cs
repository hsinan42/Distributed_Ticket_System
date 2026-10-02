using ReservationService.Business.Abstractions;
using ReservationService.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using ReservationService.Infrastructure.Persistence;
using ReservationService.Infrastructure.Persistence.Configurations;
using ReservationService.Infrastructure.ExternalServices;
using Microsoft.Extensions.Options;
using ReservationService.Infrastructure.Configuration;
using ReservationService.Infrastructure.Workers;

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
                options.UseNpgsql(connectionString));

            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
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

            return services;
        }
    }
}