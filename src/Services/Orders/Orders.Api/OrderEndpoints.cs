using BuildingBlocks.Infrastructure.Web;
using MediatR;
using Orders.Application.UseCases;

namespace Orders.Api;

internal static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/orders").WithTags("Orders");
        orders.MapGet("/", async (CurrentUser user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetMyOrdersQuery(user.Id), ct)));
        orders.MapGet("/{orderId:guid}", async (Guid orderId, CurrentUser user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetOrderQuery(user.Id, orderId), ct)));

        app.MapGet("/api/notifications", async (CurrentUser user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetMyNotificationsQuery(user.Id), ct))).WithTags("Notifications");

        return app;
    }
}
