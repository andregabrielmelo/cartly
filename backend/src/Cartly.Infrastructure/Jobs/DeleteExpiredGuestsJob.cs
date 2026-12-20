using Cartly.UseCases.Guests.DeleteExpired;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cartly.Infrastructure.Jobs;

/// <summary>
/// Sends <see cref="DeleteExpiredGuestsCommand"/> every <see cref="Interval"/>, in a scope of its
/// own, on the clock the rest of the app uses (<see cref="TimeProvider"/>). A plain hosted service
/// rather than the full template's Hangfire jobs: this is Cartly's one recurring job, running it
/// twice or missing a run is harmless (the next run deletes what's left), and it needs no storage,
/// dashboard or retries (ADR 048). A failed run is logged and the next one tries again.
/// </summary>
public sealed class DeleteExpiredGuestsJob(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<DeleteExpiredGuestsJob> logger
) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes = scopes;
    private readonly TimeProvider _time = time;
    private readonly ILogger<DeleteExpiredGuestsJob> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    /// <summary>One run: deletes the expired guests, logging the outcome. Never throws but to stop.</summary>
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var deleted = await sender.Send(new DeleteExpiredGuestsCommand(), cancellationToken);
            if (deleted.IsSuccess && deleted.GetValue() > 0)
            {
                _logger.LogInformation(
                    "Deleted {Count} expired guest accounts",
                    deleted.GetValue()
                );
            }
            else if (!deleted.IsSuccess)
            {
                _logger.LogWarning(
                    "Could not delete the expired guest accounts: {Error}",
                    deleted.Error.Description
                );
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Could not delete the expired guest accounts");
        }
    }
}
