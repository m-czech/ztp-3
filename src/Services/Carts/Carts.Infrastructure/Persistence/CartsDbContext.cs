using Carts.Domain;
using Carts.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Carts.Infrastructure.Persistence;

public sealed class CartsDbContext(DbContextOptions<CartsDbContext> options) : DbContext(options)
{
    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CartsDbContext).Assembly);
}

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> cart)
    {
        cart.ToTable("Carts");
        cart.HasKey(c => c.Id);
        cart.Property(c => c.Id).ValueGeneratedNever();
        cart.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        cart.HasIndex(c => new { c.UserId, c.Status });
        cart.HasIndex(c => c.ExpiresAt);
        cart.Ignore(c => c.Total);

        // Optimistic concurrency: EF adds "AND Version = <loaded value>" to every UPDATE/DELETE of a cart
        // and throws DbUpdateConcurrencyException when no row matched (see OptimisticConcurrencyRetryBehavior).
        cart.Property(c => c.Version).IsConcurrencyToken();

        // Items live in their own table but belong to the aggregate: they are always loaded and saved with the cart,
        // in the same transaction as the cart row (whose Version changes on every item change).
        cart.OwnsMany(c => c.Items, item =>
        {
            item.ToTable("CartItems");
            item.WithOwner().HasForeignKey("CartId");
            item.HasKey("CartId", nameof(CartItem.ProductId));
            item.Property(i => i.ProductId).ValueGeneratedNever();
            item.Property(i => i.Name).HasMaxLength(200);
            item.Property(i => i.UnitPrice).HasPrecision(18, 2);
        });
        cart.Navigation(c => c.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> message)
    {
        message.ToTable("OutboxMessages");
        message.HasKey(m => m.Id);
        message.Property(m => m.Type).HasMaxLength(100);
        message.HasIndex(m => m.OccurredAt).HasFilter("\"ProcessedAt\" IS NULL");
    }
}
