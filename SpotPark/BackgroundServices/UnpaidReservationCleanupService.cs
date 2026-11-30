using SpotPark.Application.Interfaces;

namespace SpotPark.BackgroundServices;

/// <summary>Every minute cancels reservations that were not paid before their deadline, freeing the slot.</summary>
public class UnpaidReservationCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UnpaidReservationCleanupService> _logger;

    public UnpaidReservationCleanupService(IServiceScopeFactory scopeFactory, ILogger<UnpaidReservationCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var payments = scope.ServiceProvider.GetRequiredService<IPaymentService>();
                var cancelled = await payments.ExpireUnpaidReservationsAsync();
                if (cancelled > 0)
                    _logger.LogInformation("Cancelled {Count} unpaid reservation(s) past their payment deadline", cancelled);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never let a failed run (e.g. database unavailable) stop the host; try again next tick.
                _logger.LogWarning(ex, "Unpaid reservation cleanup failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
