using MassTransit;
using Microsoft.EntityFrameworkCore;
using PrintFlow.Orders.Domain;
using PrintFlow.Orders.Infrastructure.Configurations;

namespace PrintFlow.Orders.Infrastructure;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderItemService> OrderItemServices => Set<OrderItemService>();
    public DbSet<Artwork> Artworks => Set<Artwork>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new OrderConfiguration());
        builder.ApplyConfiguration(new OrderItemConfiguration());
        builder.ApplyConfiguration(new OrderItemServiceConfiguration());
        builder.ApplyConfiguration(new ArtworkConfiguration());
        builder.ApplyConfiguration(new QuoteConfiguration());
        builder.ApplyConfiguration(new OrderPriceLineConfiguration());
        builder.ApplyConfiguration(new IdempotencyRecordConfiguration());
        builder.ApplyConfiguration(new OrderHistoryConfiguration());

        builder.HasSequence<long>("order_numbers").StartsAt(1).IncrementsBy(1);

        // Transactional outbox tables: integration events are stored with the order changes.
        builder.AddInboxStateEntity();
        builder.AddOutboxMessageEntity();
        builder.AddOutboxStateEntity();
    }
}
