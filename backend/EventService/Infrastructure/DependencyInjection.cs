using EventService.Infrastructure.Persistence;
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
                options.UseNpgsql(connectionString));

            return services;
        }
    }
}