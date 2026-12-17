using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    private const int MaxAttempts = 20;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Creates the service's database schema (and optional seed data) on startup.
    /// Retries because (a) the database container may still be starting and (b) several replicas of the same
    /// service may race to create the schema - the loser fails once and sees the schema already exists on retry.
    /// </summary>
    public static async Task InitializeDatabaseAsync<TContext>(
        this IServiceProvider services,
        Func<TContext, CancellationToken, Task>? seed = null,
        CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<TContext>();
                await db.Database.EnsureCreatedAsync(cancellationToken);
                if (seed is not null)
                {
                    await seed(db, cancellationToken);
                }
                return;
            }
            catch (Exception ex) when (attempt < MaxAttempts)
            {
                logger.LogWarning("Database initialization attempt {Attempt} failed: {Error}. Retrying...", attempt, ex.Message);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }
}
