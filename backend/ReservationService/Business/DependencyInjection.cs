using ReservationService.Business.Abstractions;
using ReservationService.Business.Concretes;
using ReservationService.Business.Configurations;

namespace ReservationService.Business
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddBusiness(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddOptions<ReservationOptions>()
                .Bind(configuration.GetSection(ReservationOptions.SectionName))
                .Validate(
                    options => options.LifetimeSeconds is >= 1 and <= 86400,
                    "Reservation:LifetimeSeconds must be between 1 and 86400."
                ).ValidateOnStart();

            services.AddScoped<IReservationManager, ReservationManager>();
            services.AddScoped<IReservationExpirationManager, ReservationExpirationManager>();
            services.AddSingleton(TimeProvider.System);

            return services;
        }
    }
}