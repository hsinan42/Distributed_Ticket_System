using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Infrastructure.Configuration;

namespace ReservationService.Infrastructure.Workers
{
    public sealed class ReservationExpirationWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IOptions<ReservationExpirationOptions> _options;
        private readonly ILogger<ReservationExpirationWorker> _logger;

        public ReservationExpirationWorker(
            IServiceScopeFactory scopeFactory,
            IOptions<ReservationExpirationOptions> options,
            ILogger<ReservationExpirationWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(_options.Value.PollIntervalSeconds));

        try
        {
            do
            {
                try
                {
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var service = scope.ServiceProvider
                        .GetRequiredService<IReservationExpirationManager>();

                    var expired = await service.ExpireDueAsync(
                        _options.Value.BatchSize,
                        stoppingToken);

                    if (expired > 0)
                    {
                        _logger.LogInformation(
                            "Expired {ReservationCount} reservations.",
                            expired);
                    }
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "Reservation expiration failed; " +
                        "retrying on next poll.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
        }
    }
}