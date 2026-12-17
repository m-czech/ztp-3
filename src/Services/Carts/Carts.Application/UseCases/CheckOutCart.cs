using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Application.UseCases;

/// <summary>
/// "As a user I want to approve the cart as ready to order, generating an order request that starts fulfillment."
/// Returns the id of the generated order request.
/// </summary>
public sealed record CheckOutCartCommand(Guid UserId, Guid CartId) : ICommand<Guid>;

internal sealed class CheckOutCartHandler(
    ICartRepository carts,
    IProductCatalog products,
    IIntegrationEventOutbox outbox,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CheckOutCartCommand, Guid>
{
    public async Task<Guid> Handle(CheckOutCartCommand command, CancellationToken cancellationToken)
    {
        var cart = await carts.GetOwnedAsync(command.CartId, command.UserId, cancellationToken);
        cart.EnsureCanCheckOut(clock.GetUtcNow());

        // All-or-nothing: fails if any lock has expired or was lost, so an order never contains products that are
        // not reserved for this user. Idempotent, which makes a concurrency retry safe.
        await products.ConfirmPurchaseAsync(cart.Id, cart.Items.Select(i => i.ProductId).ToList(), cancellationToken);

        var now = clock.GetUtcNow();
        var orderRequestId = cart.CheckOut(now);

        // The order request is stored in the same transaction as the cart status change (transactional outbox),
        // so the cart can never end up "checked out" without the order request being published.
        outbox.Enqueue(CartCheckedOutIntegrationEvent.From(cart, now));
        await unitOfWork.CommitAsync(cancellationToken);
        return orderRequestId;
    }
}
