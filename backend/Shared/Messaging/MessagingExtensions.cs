using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ticketing.Shared.Messaging;

public static class MessagingExtensions
{
    /// <summary>Registers the transactional outbox, its publisher and the idempotent consumer.</summary>
    public static IServiceCollection AddMessaging<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string queue,
        Action<SubscriptionRegistry> subscribe)
        where TContext : DbContext
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.Uri, UriKind.Absolute, out var uri)
                    && uri.Scheme is "amqp" or "amqps",
                "RabbitMq:Uri must be an amqp:// address.")
            .ValidateOnStart();

        var registry = new SubscriptionRegistry(queue);
        subscribe(registry);

        // Fail at startup if code and declared bindings drift apart.
        var bound = Topology.Bindings[queue].Order().ToArray();
        if (!bound.SequenceEqual(registry.EventNames.Order()))
        {
            throw new InvalidOperationException(
                $"Queue {queue} is bound to [{string.Join(", ", bound)}] " +
                $"but handles [{string.Join(", ", registry.EventNames)}].");
        }

        services.AddSingleton(registry);
        services.AddSingleton<RabbitMqConnection>();
        services.AddScoped<IOutbox, EfOutbox<TContext>>();
        services.AddScoped<PostCommitActions>();
        services.AddScoped<IPostCommitActions>(provider => provider.GetRequiredService<PostCommitActions>());
        services.AddHostedService<OutboxPublisher<TContext>>();
        services.AddHostedService<RabbitMqConsumer<TContext>>();

        return services;
    }
}
