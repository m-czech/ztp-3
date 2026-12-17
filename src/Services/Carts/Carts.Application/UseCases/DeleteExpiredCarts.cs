using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Application.UseCases;

/// <summary>
/// "Product locks expire after 15 minutes and the cart is deleted." Triggered periodically by a background job.
/// The product locks need no explicit release: they carry the same expiry time and the products service
/// treats an expired lock as free (see Products.Domain.Product).
/// </summary>
public sealed record DeleteExpiredCartsCommand : ICommand<int>;

internal sealed class DeleteExpiredCartsHandler(ICartRepository carts, TimeProvider clock)
    : ICommandHandler<DeleteExpiredCartsCommand, int>
{
    public Task<int> Handle(DeleteExpiredCartsCommand command, CancellationToken cancellationToken) =>
        carts.DeleteExpiredAsync(clock.GetUtcNow(), cancellationToken);
}
