using BuildingBlocks.Application;
using Carts.Application.Abstractions;
using Carts.Domain;
using Microsoft.Extensions.Options;

namespace Carts.Application.UseCases;

/// <summary>"As a user I want to create a new cart to start shopping." Returns the id of the new cart.</summary>
public sealed record CreateCartCommand(Guid UserId) : ICommand<Guid>;

internal sealed class CreateCartHandler(
    ICartRepository carts, IUnitOfWork unitOfWork, TimeProvider clock, IOptions<CartOptions> options)
    : ICommandHandler<CreateCartCommand, Guid>
{
    public async Task<Guid> Handle(CreateCartCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        // Creating and closing a cart happens on one device at a time (lab assumption), so this check does not
        // need to be race-proof. It only stops a user from opening a second cart by accident.
        if (await carts.HasActiveCartAsync(command.UserId, now, cancellationToken))
        {
            throw new ConflictException("You already have an active cart. Use GET /api/carts/current to find it.");
        }

        var cart = Cart.Create(command.UserId, now, options.Value.Lifetime);
        carts.Add(cart);
        await unitOfWork.CommitAsync(cancellationToken);
        return cart.Id;
    }
}
