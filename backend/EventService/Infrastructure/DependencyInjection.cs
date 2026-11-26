using Ticketing.Shared.Hosting;
using EventService.Business.Abstractions;
using EventService.Infrastructure.Persistence;
using EventService.Infrastructure.Repositories;
using EventService.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace EventService.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("EventDb")
                ?? throw new InvalidOperationException("EventDb connection string is missing.");

            services.AddDbContext<EventDbContext>(options =>
                options.UseNpgsql(connectionString).QuietExpectedFailures());

            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped<IEventRepository, EventRepository>();
            services.AddScoped<IShowtimeRepository, ShowtimeRepository>();

            services.AddHostedService<CatalogSeeder>();

            return services;
        }
    }
}
