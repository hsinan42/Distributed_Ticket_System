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

            return services;
        }
    }
}