using EventService.Business.Abstractions;
using EventService.Business.Concretes;

namespace EventService.Business
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddBusiness(this IServiceCollection services)
        {
            services.AddSingleton(TimeProvider.System);
            services.AddScoped<IEventManager, EventManager>();
            services.AddScoped<IMovieManager, MovieManager>();
            services.AddScoped<IHallManager, HallManager>();
            services.AddScoped<IShowtimeManager, ShowtimeManager>();

            return services;
        }
    }
}
