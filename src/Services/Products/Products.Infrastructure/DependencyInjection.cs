using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Products.Application;
using Products.Infrastructure.Persistence;

namespace Products.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddProductsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LockOptions>(configuration.GetSection(LockOptions.SectionName));
        services.AddDbContext<ProductsDbContext>(o => o.UseNpgsql(configuration.GetConnectionString("Products")));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductReadModel, ProductReadModel>();
        return services;
    }
}
