using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ticketing.Shared.Hosting;

public static class DatabaseMigrationExtensions
{
    /// <summary>
    /// Applies pending migrations when Database:MigrateOnStartup is true (the Docker Compose default),
    /// so a fresh clone works with a single "docker compose up".
    /// </summary>
    public static async Task MigrateDatabaseAsync<TContext>(this WebApplication app)
        where TContext : DbContext
    {
        if (!app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        const int maxAttempts = 10;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TContext>();
                await context.Database.MigrateAsync();
                return;
            }
            catch (Exception exception) when (attempt < maxAttempts)
            {
                app.Logger.LogWarning(
                    "Migration attempt {Attempt} failed: {Error}. Retrying.",
                    attempt, exception.Message);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }
}
