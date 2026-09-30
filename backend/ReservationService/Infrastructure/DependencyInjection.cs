using ReservationService.Business.Abstractions;
using ReservationService.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using ReservationService.Infrastructure.Persistence;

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

            return services;
        }
    }
}