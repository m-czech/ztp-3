using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Hosting;

/// <summary>
/// Runs <see cref="RunOnceAsync"/> every <paramref name="interval"/>, each time in a fresh DI scope.
/// A failing run is logged and does not stop the loop.
/// </summary>
public abstract class PeriodicBackgroundService(IServiceScopeFactory scopes, ILogger logger, TimeSpan interval)
    : BackgroundService
{
    protected ILogger Logger { get; } = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await RunOnceAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                Logger.LogError(ex, "{Service} run failed", GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    protected abstract Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken);
}
