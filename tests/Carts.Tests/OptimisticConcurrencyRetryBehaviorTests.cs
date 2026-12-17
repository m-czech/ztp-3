using BuildingBlocks.Application;
using Carts.Application.Abstractions;
using Carts.Application.Behaviors;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carts.Tests;

public class OptimisticConcurrencyRetryBehaviorTests
{
    private sealed record TestCommand : ICommand<int>;

    private sealed record TestQuery : IQuery<int>;

    [Fact]
    public async Task Command_is_re_executed_after_a_concurrency_conflict()
    {
        var behavior = new OptimisticConcurrencyRetryBehavior<TestCommand, int>(NullLogger<OptimisticConcurrencyRetryBehavior<TestCommand, int>>.Instance);
        var calls = 0;

        var result = await behavior.Handle(new TestCommand(), () => ++calls < 3 ? throw new ConcurrencyConflictException() : Task.FromResult(42), CancellationToken.None);

        Assert.Equal(42, result);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Conflict_is_reported_when_retries_are_exhausted()
    {
        var behavior = new OptimisticConcurrencyRetryBehavior<TestCommand, int>(NullLogger<OptimisticConcurrencyRetryBehavior<TestCommand, int>>.Instance);
        var calls = 0;

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            behavior.Handle(new TestCommand(), () => { calls++; throw new ConcurrencyConflictException(); }, CancellationToken.None));

        Assert.Equal(OptimisticConcurrencyRetryBehavior<TestCommand, int>.MaxAttempts, calls);
    }

    [Fact]
    public async Task Queries_are_not_retried()
    {
        var behavior = new OptimisticConcurrencyRetryBehavior<TestQuery, int>(NullLogger<OptimisticConcurrencyRetryBehavior<TestQuery, int>>.Instance);
        var calls = 0;

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            behavior.Handle(new TestQuery(), () => { calls++; throw new ConcurrencyConflictException(); }, CancellationToken.None));

        Assert.Equal(1, calls);
    }
}
