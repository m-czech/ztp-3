using BuildingBlocks.Application;
using BuildingBlocks.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace BuildingBlocks.Infrastructure.Web;

/// <summary>Translates application/domain exceptions into RFC 7807 problem details responses.</summary>
internal sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            ConflictException or DomainException => (StatusCodes.Status409Conflict, "Conflict"),
            HttpRequestException => (StatusCodes.Status503ServiceUnavailable, "Dependent service unavailable"),
            _ => (0, string.Empty),
        };
        if (status == 0)
        {
            return false; // unexpected error -> default 500 handling
        }

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = exception.Message },
        });
    }
}
