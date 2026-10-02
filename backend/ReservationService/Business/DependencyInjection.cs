using ReservationService.Business.Abstractions;
using ReservationService.Business.Concretes;

namespace ReservationService.Business
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddBusiness(
            this IServiceCollection services)
        {
            services.AddScoped<IReservationManager, ReservationManager>();
            services.AddScoped<IReservationExpirationManager, ReservationExpirationManager>();
            services.AddSingleton(TimeProvider.System);

            return services;
        }
    }
}