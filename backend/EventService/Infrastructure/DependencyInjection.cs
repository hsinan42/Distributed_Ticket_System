using EventService.Business.Abstractions;
using EventService.Business.Concretes;
using EventService.Infrastructure.Persistence;
using EventService.Infrastructure.Repositories;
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

            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped<IEventRepository, EventRepository>();
            services.AddScoped<IEventManager, EventManager>();

            return services;
        }
    }
}