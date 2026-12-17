using MediatR;
using Products.Application.UseCases;

namespace Products.Api;

internal static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        // --- public queries (exposed through the gateway) ---
        var products = app.MapGroup("/api/products").WithTags("Products");
        products.MapGet("/", async (ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetProductsQuery(), ct)));
        products.MapGet("/{productId:guid}", async (Guid productId, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetProductQuery(productId), ct)));

        // --- internal commands used by the cart service (the gateway does not expose them) ---
        // PUT/DELETE: the lock of a given cart on a given product is a resource; both operations are idempotent.
        products.MapPut("/{productId:guid}/locks/{cartId:guid}", async (Guid productId, Guid cartId, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new LockProductCommand(productId, cartId), ct)));
        products.MapDelete("/{productId:guid}/locks/{cartId:guid}", async (Guid productId, Guid cartId, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new ReleaseProductLockCommand(productId, cartId), ct);
            return Results.NoContent();
        });

        app.MapPost("/api/purchases", async (PurchaseRequest body, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new PurchaseLockedProductsCommand(body.CartId, body.ProductIds), ct);
            return Results.NoContent();
        }).WithTags("Purchases");

        return app;
    }

    internal sealed record PurchaseRequest(Guid CartId, IReadOnlyCollection<Guid> ProductIds);
}
