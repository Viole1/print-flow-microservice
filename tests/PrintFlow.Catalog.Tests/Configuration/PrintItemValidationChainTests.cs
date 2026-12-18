using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Catalog.Domain;
using PrintFlow.Catalog.Domain.Configuration;
using Xunit;

namespace PrintFlow.Catalog.Tests.Configuration;

public sealed class PrintItemValidationChainTests
{
    private static readonly Product Card = new()
    {
        Id = Guid.NewGuid(),
        Code = ProductCode.BusinessCard,
        Name = "Business Card",
        MinQuantity = 100,
        SetupFee = 5m,
        AvailableServices = []
    };

    private static readonly Format CardFormat = new() { Id = Guid.NewGuid(), Code = FormatCode.Card90X50, Name = "90x50 mm" };
    private static readonly Material Standard = new() { Id = Guid.NewGuid(), Code = MaterialCode.Standard, Name = "Standard" };
    private static readonly Material Textured = new() { Id = Guid.NewGuid(), Code = MaterialCode.Textured, Name = "Textured" };

    private static PrintItemConfigurationBuilder NewBuilder(Material material, int quantity, bool supportsUrgent = true)
    {
        var variant = new ProductVariant
        {
            Id = Guid.NewGuid(),
            ProductId = Card.Id,
            MaterialId = material.Id,
            FormatId = CardFormat.Id,
            PrintMode = PrintMode.SingleSided,
            UnitPrice = 0.05m,
            SupportsUrgent = supportsUrgent
        };
        return new PrintItemConfigurationBuilder()
            .ForVariant(Card, variant, material, CardFormat)
            .WithQuantity(quantity);
    }

    [Fact]
    public void Urgency_OnTexturedMaterial_IsRejected()
    {
        var builder = NewBuilder(Textured, 100, supportsUrgent: false).WithUrgency(true);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.IncompatibleOptions, ex.Code);
    }

    [Fact]
    public void Urgency_AboveThousand_IsRejected()
    {
        var builder = NewBuilder(Standard, 1001).WithUrgency(true);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.IncompatibleOptions, ex.Code);
    }

    [Fact]
    public void Urgency_ForEligibleItem_IsAccepted()
    {
        var config = NewBuilder(Standard, 1000).WithUrgency(true).Build();

        Assert.True(config.SupportsUrgent);
    }

    [Fact]
    public void Urgency_NotRequested_DoesNotBlockIneligibleItem()
    {
        var config = NewBuilder(Textured, 100, supportsUrgent: false).Build();

        Assert.False(config.SupportsUrgent);
    }

    [Fact]
    public void Artwork_SkippedForPreview()
    {
        NewBuilder(Standard, 100).Build();
    }

    [Fact]
    public void Artwork_MissingWhenRequired_IsRejected()
    {
        var builder = NewBuilder(Standard, 100).RequireArtwork(hasArtwork: false);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.ArtworkRequired, ex.Code);
    }

    [Fact]
    public void Artwork_PresentWhenRequired_IsAccepted()
    {
        NewBuilder(Standard, 100).RequireArtwork(hasArtwork: true).Build();
    }

    [Fact]
    public void Chain_StopsAtFirstFailingHandler()
    {
        // Quantity below minimum (QuantityHandler) must win over the later urgency/artwork handlers.
        var builder = NewBuilder(Textured, 10, supportsUrgent: false).WithUrgency(true).RequireArtwork(false);

        var ex = Assert.Throws<DomainValidationException>(() => builder.Build());
        Assert.Equal(DomainErrorCodes.InvalidConfiguration, ex.Code);
    }

    [Fact]
    public void Chain_InvokesHandlersInOrder()
    {
        var calls = new List<string>();
        var first = new RecordingHandler("first", calls);
        first.SetNext(new RecordingHandler("second", calls)).SetNext(new RecordingHandler("third", calls));

        first.Handle(null!);

        Assert.Equal(["first", "second", "third"], calls);
    }

    private sealed class RecordingHandler(string name, List<string> calls) : PrintItemValidationHandler
    {
        protected override void Check(PrintItemConfigurationContext context) => calls.Add(name);
    }
}
