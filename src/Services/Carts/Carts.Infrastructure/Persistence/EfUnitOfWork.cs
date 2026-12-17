using Carts.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Carts.Infrastructure.Persistence;

internal sealed class EfUnitOfWork(CartsDbContext db) : IUnitOfWork
{
    /// <summary>
    /// SaveChanges runs all INSERT/UPDATE/DELETE statements of the use case in ONE database transaction:
    /// the cart row (version-checked), its item rows and the outbox messages are committed together or not at all.
    /// </summary>
    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // The cart's Version changed since it was loaded: a concurrent request has committed first.
            throw Conflict(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent request inserted the same item row first. That is the same race seen from a different statement.
            throw Conflict(ex);
        }
    }

    private ConcurrencyConflictException Conflict(Exception ex)
    {
        // Forget the stale state; the retried use case will load a fresh cart.
        db.ChangeTracker.Clear();
        return new ConcurrencyConflictException(ex);
    }
}
