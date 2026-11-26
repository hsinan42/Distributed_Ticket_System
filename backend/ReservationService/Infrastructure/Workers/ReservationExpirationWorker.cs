using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Infrastructure.Configuration;

namespace ReservationService.Infrastructure.Workers
{
    public sealed class ReservationExpirationWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<ReservationExpirationOptions> options,
        ILogger<ReservationExpirationWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(
                TimeSpan.FromSeconds(options.Value.PollIntervalSeconds));

            try
            {
                do
                {
                    await SweepAsync(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal host shutdown.
            }
        }

        private async Task SweepAsync(CancellationToken stoppingToken)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var manager = scope.ServiceProvider
                    .GetRequiredService<IReservationExpirationManager>();

                var expired = await manager.ExpireDueAsync(options.Value.BatchSize, stoppingToken);

                if (expired > 0)
                    logger.LogInformation("Expired {ReservationCount} reservations.", expired);
            }
            // Cancellation during shutdown is left to the caller; every other failure is logged.
            catch (Exception exception) when (
                exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Reservation expiration failed; retrying on next poll.");
            }
        }
    }
}
