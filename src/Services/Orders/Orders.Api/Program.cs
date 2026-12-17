using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Web;
using Orders.Api;
using Orders.Application;
using Orders.Infrastructure;
using Orders.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services
    .AddOrdersApplication()
    .AddOrdersInfrastructure(builder.Configuration);

var app = builder.Build();
app.UseServiceDefaults();
app.MapOrderEndpoints();

await app.Services.InitializeDatabaseAsync<OrdersDbContext>();
await app.RunAsync();
