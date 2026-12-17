using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Web;
using Products.Api;
using Products.Application;
using Products.Infrastructure;
using Products.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddProductsApplication()
    .AddProductsInfrastructure(builder.Configuration);

var app = builder.Build();
app.UseServiceDefaults();
app.MapProductEndpoints();

await app.Services.InitializeDatabaseAsync<ProductsDbContext>(ProductCatalogSeed.SeedAsync);
await app.RunAsync();
