using BuildingBlocks.Application;
using Carts.Application.Abstractions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Carts.Application.Behaviors;

/// <summary>
/// <para><b>OPERATIONAL CONSISTENCY - how no add/remove operation is ever lost</b></para>
/// <para>
/// Scenario: the same user adds and removes products in one cart at the same time from several devices, and the
/// requests are handled by different, horizontally scaled instances of the cart service. Without protection the
/// classic "lost update" happens: two requests load the same cart, each changes its own copy, and the one that
/// saves last silently overwrites the change of the other.
/// </para>
/// <para>The cart service prevents it with optimistic concurrency control plus automatic retries:</para>
/// <list type="number">
/// <item>The <c>Cart</c> aggregate carries a <c>Version</c> number. Every state change (add, remove, checkout)
/// increments it, including changes that only touch the items table.</item>
/// <item>The infrastructure saves the aggregate with
/// <c>UPDATE "Carts" SET ..., "Version" = v + 1 WHERE "Id" = @id AND "Version" = v</c>. The item rows are written in the
/// same database transaction. If another request has committed in the meantime, the version no longer matches,
/// 0 rows are updated, the whole transaction is rolled back and <see cref="ConcurrencyConflictException"/> is thrown.
/// The database decides who wins, so this also works across any number of service instances. No in-memory locks
/// and no sticky sessions are needed.</item>
/// <item>This behavior wraps every command. When a conflict happens it runs the use case again from scratch. The
/// handler reloads the fresh cart, which already contains the competing change, and applies its own operation on
/// top of it. The result is that BOTH operations end up in the cart. None of them is lost or skipped.</item>
/// <item>The external calls made by the handlers (lock / release / confirm a product) are idempotent, so running
/// a handler again is safe.</item>
/// <item>A business conflict found on retry (e.g. a product the user removed on one device is removed again on
/// another one) is reported to the caller as a normal domain error. Nothing is changed silently.</item>
/// </list>
/// <para>If the conflict persists after <see cref="MaxAttempts"/> attempts (extreme contention), the client receives
/// HTTP 409 and may repeat the request. Even then no committed operation is overwritten.</para>
/// </summary>
public sealed class OptimisticConcurrencyRetryBehavior<TRequest, TResponse>(
    ILogger<OptimisticConcurrencyRetryBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public const int MaxAttempts = 10;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ICommandBase)
        {
            return await next(); // queries do not modify state, nothing to retry
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await next();
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {
                logger.LogInformation(
                    "Concurrent modification while handling {Command} (attempt {Attempt}), retrying on fresh state",
                    typeof(TRequest).Name, attempt);
                // Small random back-off so the competing requests do not collide again in lock-step.
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(5, 25) * attempt), cancellationToken);
            }
        }
    }
}
