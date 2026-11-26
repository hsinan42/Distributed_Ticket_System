using ReservationService.Business.Abstractions;
using ReservationService.Business.Concretes;
using ReservationService.Business.Configurations;
using ReservationService.Business.Sagas;
using Ticketing.Shared.Messaging;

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
                    "Reservation:LifetimeSeconds must be between 1 and 86400.")
                .Validate(
                    options => options.MaxSeatsPerHold is >= 1 and <= 20,
                    "Reservation:MaxSeatsPerHold must be between 1 and 20.")
                .Validate(
                    options => options.PaymentWindowSeconds is >= 5 and <= 3600,
                    "Reservation:PaymentWindowSeconds must be between 5 and 3600.")
                .ValidateOnStart();

            services.AddScoped<IReservationManager, ReservationManager>();
            services.AddScoped<IReservationExpirationManager, ReservationExpirationManager>();
            services.AddScoped<IIntegrationEventHandler<OrderCreated>, OrderCreatedHandler>();
            services.AddScoped<IIntegrationEventHandler<PaymentSucceeded>, PaymentSucceededHandler>();
            services.AddScoped<IIntegrationEventHandler<PaymentFailed>, PaymentFailedHandler>();
            services.AddSingleton(TimeProvider.System);

            return services;
        }
    }
}
