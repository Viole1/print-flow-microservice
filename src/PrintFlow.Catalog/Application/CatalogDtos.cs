namespace PrintFlow.Catalog.Application;

public sealed record ProductSummaryDto(
    Guid Id,
    string Code,
    string Name,
    int MinQuantity,
    decimal SetupFee);

public sealed record MaterialDto(Guid Id, string Code, string Name);

public sealed record FormatDto(Guid Id, string Code, string Name);

public sealed record ServiceOptionDto(
    Guid Id,
    string Code,
    string Name,
    string ChargeType,
    decimal Price);

public sealed record ProductVariantDto(
    Guid Id,
    Guid MaterialId,
    Guid FormatId,
    string PrintMode,
    decimal UnitPrice,
    bool SupportsUrgent);

public sealed record ProductConfigurationDto(
    Guid ProductId,
    string ProductCode,
    string ProductName,
    int MinQuantity,
    decimal SetupFee,
    IReadOnlyList<MaterialDto> Materials,
    IReadOnlyList<FormatDto> Formats,
    IReadOnlyList<ProductVariantDto> Variants,
    IReadOnlyList<ServiceOptionDto> Services);
