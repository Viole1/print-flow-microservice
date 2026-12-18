using Microsoft.EntityFrameworkCore;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Infrastructure;

public static class CatalogSeed
{
    private static readonly DateTimeOffset SeedTimestamp = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // Products
    private static readonly Guid BusinessCardId = Guid.Parse("00000000-0000-0000-0001-000000000001");
    private static readonly Guid PosterId = Guid.Parse("00000000-0000-0000-0001-000000000002");
    private static readonly Guid BookletId = Guid.Parse("00000000-0000-0000-0001-000000000003");

    // Materials
    private static readonly Guid StandardId = Guid.Parse("00000000-0000-0000-0002-000000000001");
    private static readonly Guid GlossyId = Guid.Parse("00000000-0000-0000-0002-000000000002");
    private static readonly Guid TexturedId = Guid.Parse("00000000-0000-0000-0002-000000000003");

    // Formats
    private static readonly Guid Card90X50Id = Guid.Parse("00000000-0000-0000-0003-000000000001");
    private static readonly Guid A5Id = Guid.Parse("00000000-0000-0000-0003-000000000002");
    private static readonly Guid A4Id = Guid.Parse("00000000-0000-0000-0003-000000000003");
    private static readonly Guid A3Id = Guid.Parse("00000000-0000-0000-0003-000000000004");
    private static readonly Guid A2Id = Guid.Parse("00000000-0000-0000-0003-000000000005");
    private static readonly Guid A1Id = Guid.Parse("00000000-0000-0000-0003-000000000006");

    // Service options
    private static readonly Guid LaminationId = Guid.Parse("00000000-0000-0000-0004-000000000001");
    private static readonly Guid RoundedCornersId = Guid.Parse("00000000-0000-0000-0004-000000000002");
    private static readonly Guid PackagingId = Guid.Parse("00000000-0000-0000-0004-000000000003");

    public static void Apply(ModelBuilder builder)
    {
        builder.Entity<Product>().HasData(
            new Product { Id = BusinessCardId, Code = ProductCode.BusinessCard, Name = "Business Card", MinQuantity = 100, SetupFee = 5.00m, IsActive = true },
            new Product { Id = PosterId, Code = ProductCode.Poster, Name = "Poster", MinQuantity = 1, SetupFee = 8.00m, IsActive = true },
            new Product { Id = BookletId, Code = ProductCode.Booklet, Name = "Booklet", MinQuantity = 50, SetupFee = 10.00m, IsActive = true });

        builder.Entity<Material>().HasData(
            new Material { Id = StandardId, Code = MaterialCode.Standard, Name = "Standard", IsActive = true },
            new Material { Id = GlossyId, Code = MaterialCode.Glossy, Name = "Glossy", IsActive = true },
            new Material { Id = TexturedId, Code = MaterialCode.Textured, Name = "Textured", IsActive = true });

        builder.Entity<Format>().HasData(
            new Format { Id = Card90X50Id, Code = FormatCode.Card90X50, Name = "90x50 mm" },
            new Format { Id = A5Id, Code = FormatCode.A5, Name = "A5" },
            new Format { Id = A4Id, Code = FormatCode.A4, Name = "A4" },
            new Format { Id = A3Id, Code = FormatCode.A3, Name = "A3" },
            new Format { Id = A2Id, Code = FormatCode.A2, Name = "A2" },
            new Format { Id = A1Id, Code = FormatCode.A1, Name = "A1" });

        builder.Entity<ServiceOption>().HasData(
            new ServiceOption { Id = LaminationId, Code = ServiceCode.Lamination, Name = "Lamination", ChargeType = ChargeType.PerUnit, Price = 0.15m, IsActive = true },
            new ServiceOption { Id = RoundedCornersId, Code = ServiceCode.RoundedCorners, Name = "Rounded corners", ChargeType = ChargeType.PerUnit, Price = 0.05m, IsActive = true },
            new ServiceOption { Id = PackagingId, Code = ServiceCode.Packaging, Name = "Packaging", ChargeType = ChargeType.Fixed, Price = 2.00m, IsActive = true });

        builder.Entity<ProductService>().HasData(
            new ProductService { ProductId = BusinessCardId, ServiceOptionId = LaminationId },
            new ProductService { ProductId = BusinessCardId, ServiceOptionId = RoundedCornersId },
            new ProductService { ProductId = BusinessCardId, ServiceOptionId = PackagingId },
            new ProductService { ProductId = PosterId, ServiceOptionId = LaminationId },
            new ProductService { ProductId = PosterId, ServiceOptionId = PackagingId },
            new ProductService { ProductId = BookletId, ServiceOptionId = LaminationId },
            new ProductService { ProductId = BookletId, ServiceOptionId = PackagingId });

        builder.Entity<ProductVariant>().HasData(
            // Business cards: Card90x50, all materials, single/double sided.
            Variant(1, BusinessCardId, StandardId, Card90X50Id, PrintMode.SingleSided, 0.05m, true),
            Variant(2, BusinessCardId, StandardId, Card90X50Id, PrintMode.DoubleSided, 0.08m, true),
            Variant(3, BusinessCardId, GlossyId, Card90X50Id, PrintMode.SingleSided, 0.07m, true),
            Variant(4, BusinessCardId, GlossyId, Card90X50Id, PrintMode.DoubleSided, 0.10m, true),
            Variant(5, BusinessCardId, TexturedId, Card90X50Id, PrintMode.SingleSided, 0.09m, false),
            Variant(6, BusinessCardId, TexturedId, Card90X50Id, PrintMode.DoubleSided, 0.13m, false),

            // Posters: A3/A2/A1, Standard/Glossy, single sided only.
            Variant(7, PosterId, StandardId, A3Id, PrintMode.SingleSided, 1.20m, true),
            Variant(8, PosterId, GlossyId, A3Id, PrintMode.SingleSided, 1.50m, true),
            Variant(9, PosterId, StandardId, A2Id, PrintMode.SingleSided, 2.00m, true),
            Variant(10, PosterId, GlossyId, A2Id, PrintMode.SingleSided, 2.50m, true),
            Variant(11, PosterId, StandardId, A1Id, PrintMode.SingleSided, 3.50m, true),
            Variant(12, PosterId, GlossyId, A1Id, PrintMode.SingleSided, 4.20m, true),

            // Booklets: A4/A5, Standard/Glossy, double sided only.
            Variant(13, BookletId, StandardId, A4Id, PrintMode.DoubleSided, 0.60m, true),
            Variant(14, BookletId, GlossyId, A4Id, PrintMode.DoubleSided, 0.75m, true),
            Variant(15, BookletId, StandardId, A5Id, PrintMode.DoubleSided, 0.40m, true),
            Variant(16, BookletId, GlossyId, A5Id, PrintMode.DoubleSided, 0.50m, true));

        builder.Entity<PricingSettings>().HasData(new PricingSettings
        {
            Id = Guid.Parse("00000000-0000-0000-0005-000000000001"),
            Version = 1,
            Currency = "EUR",
            UrgencyRate = 0.20m,
            DeliveryFee = 10.00m,
            VolumeThreshold = 100.00m,
            VolumeDiscountRate = 0.05m,
            UpdatedAt = SeedTimestamp
        });

        builder.Entity<PromoCode>().HasData(new PromoCode
        {
            Id = Guid.Parse("00000000-0000-0000-0006-000000000001"),
            Code = "PRINT10",
            DiscountRate = 0.10m,
            MinSubtotal = 50.00m,
            ValidFrom = SeedTimestamp,
            ValidTo = new DateTimeOffset(2030, 12, 31, 0, 0, 0, TimeSpan.Zero),
            IsActive = true
        });
    }

    private static ProductVariant Variant(int seq, Guid productId, Guid materialId, Guid formatId, PrintMode printMode, decimal unitPrice, bool supportsUrgent) => new()
    {
        Id = Guid.Parse($"00000000-0000-0000-0007-{seq:D12}"),
        ProductId = productId,
        MaterialId = materialId,
        FormatId = formatId,
        PrintMode = printMode,
        UnitPrice = unitPrice,
        SupportsUrgent = supportsUrgent,
        IsActive = true
    };
}
