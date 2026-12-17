using BuildingBlocks.Infrastructure.Web;
using Carts.Application.UseCases;
using MediatR;

namespace Carts.Api;

/// <summary>
/// HTTP adapter. Each endpoint only translates HTTP into a command or query and sends it through the mediator.
/// No business logic lives here.
/// </summary>
internal static class CartEndpoints
{
    public static IEndpointRouteBuilder MapCartEndpoints(this IEndpointRouteBuilder app)
    {
        var carts = app.MapGroup("/api/carts").WithTags("Carts");

        // --- commands (change state) ---
        carts.MapPost("/", async (CurrentUser user, ISender sender, CancellationToken ct) =>
        {
            var cartId = await sender.Send(new CreateCartCommand(user.Id), ct);
            return Results.Created($"/api/carts/{cartId}", new { cartId });
        });

        carts.MapPost("/{cartId:guid}/items", async (Guid cartId, AddItemRequest body, CurrentUser user, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new AddProductToCartCommand(user.Id, cartId, body.ProductId), ct);
            return Results.NoContent();
        });

        carts.MapDelete("/{cartId:guid}/items/{productId:guid}", async (Guid cartId, Guid productId, CurrentUser user, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new RemoveProductFromCartCommand(user.Id, cartId, productId), ct);
            return Results.NoContent();
        });

        carts.MapPost("/{cartId:guid}/checkout", async (Guid cartId, CurrentUser user, ISender sender, CancellationToken ct) =>
        {
            var orderRequestId = await sender.Send(new CheckOutCartCommand(user.Id, cartId), ct);
            return Results.Accepted($"/api/orders/{orderRequestId}", new { orderRequestId });
        });

        // --- queries (read only) ---
        carts.MapGet("/current", async (CurrentUser user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetActiveCartQuery(user.Id), ct)));

        carts.MapGet("/{cartId:guid}", async (Guid cartId, CurrentUser user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetCartQuery(user.Id, cartId), ct)));

        return app;
    }

    internal sealed record AddItemRequest(Guid ProductId);
}
