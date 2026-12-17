using BuildingBlocks.Infrastructure.Messaging;
using Carts.Application;
using Carts.Application.Abstractions;
using Carts.Infrastructure.Jobs;
using Carts.Infrastructure.Messaging;
using Carts.Infrastructure.Persistence;
using Carts.Infrastructure.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carts.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCartsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CartOptions>(configuration.GetSection(CartOptions.SectionName));
        services.AddCartsPersistence(o => o.UseNpgsql(configuration.GetConnectionString("Carts")));

        // The standard resilience handler retries transient failures (5xx, timeouts). That is safe because every
        // products-service operation used by the cart is idempotent.
        services.AddHttpClient<IProductCatalog, ProductServiceClient>(client =>
                client.BaseAddress = new Uri(configuration["Services:Products"]
                                             ?? throw new InvalidOperationException("Missing 'Services:Products' URL.")))
            .AddStandardResilienceHandler();

        services.AddRabbitMq(configuration);
        services.AddSingleton<RabbitMqPublisher>();
        services.AddHostedService<OutboxPublisher>();
        services.AddHostedService<ExpiredCartsCleanupJob>();
        return services;
    }

    /// <summary>Persistence only. Separated so tests can plug in another database provider.</summary>
    public static IServiceCollection AddCartsPersistence(this IServiceCollection services, Action<DbContextOptionsBuilder> configureDb)
    {
        services.AddDbContext<CartsDbContext>(configureDb);
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IIntegrationEventOutbox, EfOutbox>();
        services.AddScoped<ICartReadModel, CartReadModel>();
        return services;
    }
}
