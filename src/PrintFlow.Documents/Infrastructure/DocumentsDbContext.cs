using Microsoft.EntityFrameworkCore;
using PrintFlow.Documents.Domain;

namespace PrintFlow.Documents.Infrastructure;

public sealed class DocumentsDbContext(DbContextOptions<DocumentsDbContext> options) : DbContext(options)
{
    public DbSet<OrderDocument> OrderDocuments => Set<OrderDocument>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<OrderDocument>(b =>
        {
            b.ToTable("order_documents");
            b.HasKey(d => d.Id);
            b.Property(d => d.Format).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(d => d.StorageKey).HasMaxLength(512).IsRequired();
            b.HasIndex(d => d.StorageKey).IsUnique();
            b.HasIndex(d => new { d.OrderId, d.Format, d.TemplateVersion }).IsUnique();
        });
    }
}
