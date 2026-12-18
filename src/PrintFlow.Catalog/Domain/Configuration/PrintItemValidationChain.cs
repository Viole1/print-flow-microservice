using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;

namespace PrintFlow.Catalog.Domain.Configuration;

/// <summary>
/// Everything the validation chain needs to check one candidate configuration before
/// <see cref="PrintItemConfigurationBuilder.Build"/> produces an immutable
/// <see cref="PrintItemConfiguration"/>.
/// </summary>
public sealed class PrintItemConfigurationContext
{
    public required Product Product { get; init; }
    public required ProductVariant Variant { get; init; }
    public required Material Material { get; init; }
    public required Format Format { get; init; }
    public required int? Quantity { get; init; }
    public required int? FoldCount { get; init; }
    public required IReadOnlyList<ServiceOption> SelectedServices { get; init; }

    /// <summary>The order requests urgent production, which every item must support.</summary>
    public bool UrgencyRequested { get; init; }

    /// <summary>False for preview pricing: the artwork handler is then skipped (spec section 6, pattern 8).</summary>
    public bool ArtworkRequired { get; init; }
    public bool HasArtwork { get; init; }
}

/// <summary>
/// Chain of Responsibility (spec section 6, pattern 8): each handler performs one check and then
/// passes the context to its successor; the first failing handler throws and stops the chain.
/// </summary>
public abstract class PrintItemValidationHandler
{
    private PrintItemValidationHandler? _next;

    /// <summary>Links <paramref name="next"/> after this handler and returns it to allow fluent chaining.</summary>
    public PrintItemValidationHandler SetNext(PrintItemValidationHandler next)
    {
        _next = next;
        return next;
    }

    public void Handle(PrintItemConfigurationContext context)
    {
        Check(context);
        _next?.Handle(context);
    }

    protected abstract void Check(PrintItemConfigurationContext context);
}

public static class PrintItemValidationChain
{
    /// <summary>Parameters -> compatibility -> quantity -> urgency -> artwork (spec section 6, pattern 8).</summary>
    public static PrintItemValidationHandler Create()
    {
        var head = new ParametersHandler();
        head.SetNext(new CompatibilityHandler())
            .SetNext(new QuantityHandler())
            .SetNext(new UrgencyHandler())
            .SetNext(new ArtworkHandler());
        return head;
    }
}

/// <summary>Structural checks: quantity is present and positive, fold count is set only for booklets.</summary>
public sealed class ParametersHandler : PrintItemValidationHandler
{
    protected override void Check(PrintItemConfigurationContext context)
    {
        if (context.Quantity is not { } quantity || quantity <= 0)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                "Quantity must be a positive integer.",
                new Dictionary<string, string[]> { ["quantity"] = ["Quantity is required and must be positive."] });
        }

        if (context.Product.Code != ProductCode.Booklet && context.FoldCount is not null)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                "Fold count is only applicable to booklets.",
                new Dictionary<string, string[]> { ["foldCount"] = ["Fold count must not be set for this product."] });
        }

        if (context.Product.Code == ProductCode.Booklet && context.FoldCount is null)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                "Fold count is required for booklets.",
                new Dictionary<string, string[]> { ["foldCount"] = ["Fold count is required for booklets."] });
        }
    }
}

/// <summary>Service availability and format/material/service combinations (spec section 4).</summary>
public sealed class CompatibilityHandler : PrintItemValidationHandler
{
    protected override void Check(PrintItemConfigurationContext context)
    {
        var duplicateCode = context.SelectedServices
            .GroupBy(s => s.Code)
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicateCode is not null)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                $"Service '{duplicateCode.Key}' is selected more than once.");
        }

        var availableCodes = context.Product.AvailableServices.Select(s => s.Code).ToHashSet();
        var unavailable = context.SelectedServices.FirstOrDefault(s => !availableCodes.Contains(s.Code));
        if (unavailable is not null)
        {
            throw new DomainValidationException(
                DomainErrorCodes.IncompatibleOptions,
                $"Service '{unavailable.Code}' is not available for product '{context.Product.Code}'.");
        }

        if (context.SelectedServices.Any(s => s.Code == ServiceCode.RoundedCorners)
            && context.Product.Code != ProductCode.BusinessCard)
        {
            throw new DomainValidationException(
                DomainErrorCodes.IncompatibleOptions,
                "Rounded corners are only available for business cards.");
        }

        if (context.SelectedServices.Any(s => s.Code == ServiceCode.Lamination)
            && context.Material.Code == MaterialCode.Textured)
        {
            throw new DomainValidationException(
                DomainErrorCodes.IncompatibleOptions,
                "Lamination is not available for the Textured material.");
        }

        if (context.Product.Code == ProductCode.Booklet)
        {
            var allowed = context.Format.Code switch
            {
                FormatCode.A4 => new[] { 1, 2 },
                FormatCode.A5 => new[] { 1 },
                _ => throw new DomainValidationException(
                    DomainErrorCodes.InvalidConfiguration,
                    "Booklets are only available in A4 or A5 format.")
            };

            if (context.FoldCount is not { } foldCount || !allowed.Contains(foldCount))
            {
                throw new DomainValidationException(
                    DomainErrorCodes.InvalidConfiguration,
                    $"Fold count for {context.Format.Code} must be one of: {string.Join(", ", allowed)}.",
                    new Dictionary<string, string[]> { ["foldCount"] = [$"Allowed values: {string.Join(", ", allowed)}."] });
            }
        }
    }
}

public sealed class QuantityHandler : PrintItemValidationHandler
{
    public const int MaxQuantity = 10_000;

    protected override void Check(PrintItemConfigurationContext context)
    {
        var quantity = context.Quantity!.Value;

        if (quantity > MaxQuantity)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                $"Quantity must not exceed {MaxQuantity}.",
                new Dictionary<string, string[]> { ["quantity"] = [$"Quantity must not exceed {MaxQuantity}."] });
        }

        if (quantity < context.Product.MinQuantity)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidConfiguration,
                $"Quantity must be at least {context.Product.MinQuantity} for {context.Product.Code}.",
                new Dictionary<string, string[]> { ["quantity"] = [$"Minimum quantity for this product is {context.Product.MinQuantity}."] });
        }
    }
}

/// <summary>Urgency is unavailable for Textured material and for runs above <see cref="MaxUrgentQuantity"/>.</summary>
public sealed class UrgencyHandler : PrintItemValidationHandler
{
    public const int MaxUrgentQuantity = 1000;

    protected override void Check(PrintItemConfigurationContext context)
    {
        if (!context.UrgencyRequested)
        {
            return;
        }

        if (!context.Variant.SupportsUrgent
            || context.Material.Code == MaterialCode.Textured
            || context.Quantity > MaxUrgentQuantity)
        {
            throw new DomainValidationException(
                DomainErrorCodes.IncompatibleOptions,
                "Urgent production is not available for this item (Textured material or quantity above 1000).");
        }
    }
}

/// <summary>Requires an uploaded artwork; skipped unless <see cref="PrintItemConfigurationContext.ArtworkRequired"/>.</summary>
public sealed class ArtworkHandler : PrintItemValidationHandler
{
    protected override void Check(PrintItemConfigurationContext context)
    {
        if (context.ArtworkRequired && !context.HasArtwork)
        {
            throw new DomainValidationException(
                DomainErrorCodes.ArtworkRequired,
                "Every item must have an uploaded artwork.");
        }
    }
}
