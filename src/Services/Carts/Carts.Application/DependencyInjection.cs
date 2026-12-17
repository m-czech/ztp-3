using Carts.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace Carts.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCartsApplication(this IServiceCollection services)
    {
        services.AddOptions<CartOptions>();
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(OptimisticConcurrencyRetryBehavior<,>));
        });
        return services;
    }
}
