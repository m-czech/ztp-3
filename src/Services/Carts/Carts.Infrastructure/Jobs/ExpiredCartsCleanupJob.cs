using BuildingBlocks.Infrastructure.Hosting;
using Carts.Application.UseCases;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Carts.Infrastructure.Jobs;

/// <summary>Periodically triggers the <see cref="DeleteExpiredCartsCommand"/> use case.</summary>
internal sealed class ExpiredCartsCleanupJob(IServiceScopeFactory scopes, ILogger<ExpiredCartsCleanupJob> logger)
    : PeriodicBackgroundService(scopes, logger, TimeSpan.FromSeconds(15))
{
    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var deleted = await services.GetRequiredService<ISender>().Send(new DeleteExpiredCartsCommand(), cancellationToken);
        if (deleted > 0)
        {
            Logger.LogInformation("Deleted {Count} expired cart(s)", deleted);
        }
    }
}
