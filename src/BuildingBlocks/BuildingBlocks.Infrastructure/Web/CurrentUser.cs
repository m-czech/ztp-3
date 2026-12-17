using Microsoft.AspNetCore.Http;

namespace BuildingBlocks.Infrastructure.Web;

/// <summary>
/// The user performing the request, identified by a unique identifier (GUID) sent in the <c>X-User-Id</c> header.
/// Authentication is out of scope of the lab: in production this id would come from a validated token (e.g. the JWT "sub" claim)
/// and only this binder would change.
/// Used as a minimal-API parameter; if the header is missing or invalid the framework answers 400 Bad Request.
/// </summary>
public readonly record struct CurrentUser(Guid Id)
{
    public const string HeaderName = "X-User-Id";

    public static ValueTask<CurrentUser?> BindAsync(HttpContext context) =>
        ValueTask.FromResult<CurrentUser?>(
            Guid.TryParse(context.Request.Headers[HeaderName], out var id) && id != Guid.Empty
                ? new CurrentUser(id)
                : null);
}
