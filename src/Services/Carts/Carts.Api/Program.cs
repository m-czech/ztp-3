using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Web;
using Carts.Api;
using Carts.Application;
using Carts.Infrastructure;
using Carts.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddCartsApplication()
    .AddCartsInfrastructure(builder.Configuration);

var app = builder.Build();
app.UseServiceDefaults();
app.MapCartEndpoints();

await app.Services.InitializeDatabaseAsync<CartsDbContext>();
await app.RunAsync();
