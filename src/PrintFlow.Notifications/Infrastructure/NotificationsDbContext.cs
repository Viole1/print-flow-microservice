using Microsoft.EntityFrameworkCore;
using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Infrastructure;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Recipient> Recipients => Set<Recipient>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Notification>(b =>
        {
            b.ToTable("notifications");
            b.HasKey(n => n.Id);
            b.Property(n => n.Id).ValueGeneratedNever();
            b.Property(n => n.Type).HasMaxLength(64).IsRequired();
            b.Property(n => n.Message).HasMaxLength(1000).IsRequired();
            b.HasIndex(n => new { n.UserId, n.ReadAt });
        });

        builder.Entity<Recipient>(b =>
        {
            b.ToTable("recipients");
            b.HasKey(r => r.UserId);
            b.Property(r => r.UserId).ValueGeneratedNever();
            b.Property(r => r.Email).HasMaxLength(320).IsRequired();
            b.Property(r => r.DisplayName).HasMaxLength(256).IsRequired();
        });
    }
}
