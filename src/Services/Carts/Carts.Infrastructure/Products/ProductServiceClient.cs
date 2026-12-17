using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Application;
using Carts.Application.Abstractions;

namespace Carts.Infrastructure.Products;

/// <summary>HTTP adapter for the Products service (the only way the cart service talks to it).</summary>
internal sealed class ProductServiceClient(HttpClient http) : IProductCatalog
{
    public async Task<ProductLock> LockAsync(Guid productId, Guid cartId, CancellationToken cancellationToken)
    {
        using var response = await http.PutAsync($"api/products/{productId}/locks/{cartId}", content: null, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<ProductLock>(cancellationToken)
               ?? throw new HttpRequestException("Products service returned an empty lock.");
    }

    public async Task ReleaseAsync(Guid productId, Guid cartId, CancellationToken cancellationToken)
    {
        using var response = await http.DeleteAsync($"api/products/{productId}/locks/{cartId}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task ConfirmPurchaseAsync(Guid cartId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("api/purchases", new { cartId, productIds }, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    /// <summary>Translates the products service's business errors back into application exceptions.</summary>
    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var detail = await ReadDetailAsync(response, cancellationToken);
        throw response.StatusCode switch
        {
            HttpStatusCode.NotFound => new NotFoundException(detail),
            HttpStatusCode.Conflict => new ConflictException(detail),
            _ => new HttpRequestException($"Products service responded {(int)response.StatusCode}: {detail}", null, response.StatusCode),
        };
    }

    private static async Task<string> ReadDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>(cancellationToken);
            return problem?.Detail ?? response.ReasonPhrase ?? "Unknown error";
        }
        catch (Exception)
        {
            return response.ReasonPhrase ?? "Unknown error";
        }
    }

    private sealed record Problem(string? Detail);
}
