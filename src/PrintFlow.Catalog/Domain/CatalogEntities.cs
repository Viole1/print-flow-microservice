namespace PrintFlow.Catalog.Domain;

public sealed class Product
{
    public Guid Id { get; set; }
    public ProductCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MinQuantity { get; set; }
    public decimal SetupFee { get; set; }
    public bool IsActive { get; set; } = true;

    public List<ProductVariant> Variants { get; set; } = [];
    public List<ServiceOption> AvailableServices { get; set; } = [];
}

public sealed class Material
{
    public Guid Id { get; set; }
    public MaterialCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class Format
{
    public Guid Id { get; set; }
    public FormatCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class ProductVariant
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid MaterialId { get; set; }
    public Guid FormatId { get; set; }
    public PrintMode PrintMode { get; set; }
    public decimal UnitPrice { get; set; }
    public bool SupportsUrgent { get; set; }
    public bool IsActive { get; set; } = true;

    public Product? Product { get; set; }
    public Material? Material { get; set; }
    public Format? Format { get; set; }
}

public sealed class ServiceOption
{
    public Guid Id { get; set; }
    public ServiceCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public ChargeType ChargeType { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ProductService
{
    public Guid ProductId { get; set; }
    public Guid ServiceOptionId { get; set; }
}

public sealed class PricingSettings
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public string Currency { get; set; } = "EUR";
    public decimal UrgencyRate { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal VolumeThreshold { get; set; }
    public decimal VolumeDiscountRate { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PromoCode
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public decimal DiscountRate { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}
