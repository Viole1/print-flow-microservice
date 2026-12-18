using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;
using Xunit;

namespace PrintFlow.Orders.Tests;

public sealed class OrderTests
{
    [Fact]
    public void CreateDraft_StartsInDraftWithVersionOne()
    {
        var order = Order.CreateDraft(Guid.NewGuid());

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(1, order.Version);
        Assert.Empty(order.Items);
    }

    [Fact]
    public void EnsureEditable_AllowsDraft()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var exception = Record.Exception(order.EnsureEditable);
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(OrderStatus.Submitted)]
    [InlineData(OrderStatus.Accepted)]
    [InlineData(OrderStatus.RequiresChanges)]
    [InlineData(OrderStatus.Completed)]
    public void EnsureEditable_RejectsNonDraftStatuses(OrderStatus status)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var ex = Assert.Throws<DomainValidationException>(order.EnsureEditable);
        Assert.Equal(DomainErrorCodes.InvalidStateTransition, ex.Code);
    }

    [Theory]
    [InlineData(OrderStatus.Draft)]
    [InlineData(OrderStatus.RequiresChanges)]
    public void EnsureArtworkReplaceable_AllowsDraftAndRequiresChanges(OrderStatus status)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureArtworkReplaceable);
        Assert.Null(exception);
    }

    [Fact]
    public void EnsureArtworkReplaceable_RejectsSubmitted()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;

        var ex = Assert.Throws<DomainValidationException>(order.EnsureArtworkReplaceable);
        Assert.Equal(DomainErrorCodes.InvalidStateTransition, ex.Code);
    }

    [Fact]
    public void CheckVersion_RejectsMismatch()
    {
        var order = Order.CreateDraft(Guid.NewGuid());

        var ex = Assert.Throws<DomainValidationException>(() => order.CheckVersion(order.Version + 1));
        Assert.Equal(DomainErrorCodes.OrderVersionConflict, ex.Code);
    }

    [Fact]
    public void CheckVersion_AcceptsMatch()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var exception = Record.Exception(() => order.CheckVersion(order.Version));
        Assert.Null(exception);
    }

    [Fact]
    public void Touch_IncrementsVersionAndUpdatesTimestamp()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var originalVersion = order.Version;
        var originalUpdatedAt = order.UpdatedAt;

        Thread.Sleep(5);
        order.Touch();

        Assert.Equal(originalVersion + 1, order.Version);
        Assert.True(order.UpdatedAt > originalUpdatedAt);
    }

    [Theory]
    [InlineData(OrderStatus.Draft)]
    [InlineData(OrderStatus.Submitted)]
    [InlineData(OrderStatus.RequiresChanges)]
    public void EnsureCancellable_AllowsDraftSubmittedAndRequiresChanges(OrderStatus status)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureCancellable);
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted)]
    [InlineData(OrderStatus.InProduction)]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    public void EnsureCancellable_RejectsOtherStatuses(OrderStatus status)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var ex = Assert.Throws<DomainValidationException>(order.EnsureCancellable);
        Assert.Equal(DomainErrorCodes.InvalidStateTransition, ex.Code);
    }

    [Fact]
    public void MarkSubmitted_SetsNumberStatusAndBumpsVersion()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var originalVersion = order.Version;

        order.MarkSubmitted("PF-000001", Guid.NewGuid());

        Assert.Equal(OrderStatus.Submitted, order.Status);
        Assert.Equal("PF-000001", order.Number);
        Assert.NotNull(order.SubmittedAt);
        Assert.Equal(originalVersion + 1, order.Version);
    }

    [Fact]
    public void MarkSubmitted_DoesNotOverwriteExistingNumber()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Number = "PF-000042";

        order.MarkSubmitted("PF-000099", Guid.NewGuid());

        Assert.Equal("PF-000042", order.Number);
    }

    [Fact]
    public void MarkCancelled_SetsStatusAndBumpsVersion()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var originalVersion = order.Version;

        order.MarkCancelled(Guid.NewGuid());

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(originalVersion + 1, order.Version);
    }

    [Fact]
    public void EnsureArtworksComplete_RejectsEmptyOrder()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        var ex = Assert.Throws<DomainValidationException>(order.EnsureArtworksComplete);
        Assert.Equal(DomainErrorCodes.ArtworkRequired, ex.Code);
    }

    [Fact]
    public void EnsureArtworksComplete_RejectsItemWithoutArtwork()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Items.Add(new OrderItem { Id = Guid.NewGuid(), OrderId = order.Id, CurrentArtworkId = null });

        var ex = Assert.Throws<DomainValidationException>(order.EnsureArtworksComplete);
        Assert.Equal(DomainErrorCodes.ArtworkRequired, ex.Code);
    }

    [Fact]
    public void EnsureArtworksComplete_AllowsWhenEveryItemHasArtwork()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Items.Add(new OrderItem { Id = Guid.NewGuid(), OrderId = order.Id, CurrentArtworkId = Guid.NewGuid() });

        var exception = Record.Exception(order.EnsureArtworksComplete);
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(OrderStatus.Submitted, true)]
    [InlineData(OrderStatus.Draft, false)]
    [InlineData(OrderStatus.Accepted, false)]
    public void EnsureAcceptable_OnlyAllowsSubmitted(OrderStatus status, bool allowed)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureAcceptable);
        Assert.Equal(allowed, exception is null);
    }

    [Fact]
    public void Accept_TransitionsToAcceptedAndBumpsVersion()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;
        var originalVersion = order.Version;

        order.Accept(Guid.NewGuid());

        Assert.Equal(OrderStatus.Accepted, order.Status);
        Assert.Equal(originalVersion + 1, order.Version);
    }

    [Fact]
    public void RequestChanges_RequiresNonEmptyComment()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;

        var ex = Assert.Throws<DomainValidationException>(() => order.RequestChanges(Guid.NewGuid(), "  "));
        Assert.Equal(DomainErrorCodes.CommentRequired, ex.Code);
    }

    [Fact]
    public void RequestChanges_TransitionsToRequiresChanges()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;

        order.RequestChanges(Guid.NewGuid(), "Please re-upload the artwork in CMYK.");

        Assert.Equal(OrderStatus.RequiresChanges, order.Status);
    }

    [Theory]
    [InlineData(OrderStatus.Accepted, true)]
    [InlineData(OrderStatus.Submitted, false)]
    public void EnsureStartProductionAllowed_OnlyAllowsAccepted(OrderStatus status, bool allowed)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureStartProductionAllowed);
        Assert.Equal(allowed, exception is null);
    }

    [Theory]
    [InlineData(OrderStatus.InProduction, true)]
    [InlineData(OrderStatus.Accepted, false)]
    public void EnsureMarkReadyAllowed_OnlyAllowsInProduction(OrderStatus status, bool allowed)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureMarkReadyAllowed);
        Assert.Equal(allowed, exception is null);
    }

    [Theory]
    [InlineData(OrderStatus.Ready, true)]
    [InlineData(OrderStatus.InProduction, false)]
    public void EnsureCompleteAllowed_OnlyAllowsReady(OrderStatus status, bool allowed)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureCompleteAllowed);
        Assert.Equal(allowed, exception is null);
    }

    [Fact]
    public void Complete_SetsCompletedAtAndStatus()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Ready;

        order.Complete(Guid.NewGuid());

        Assert.Equal(OrderStatus.Completed, order.Status);
        Assert.NotNull(order.CompletedAt);
    }

    [Theory]
    [InlineData(OrderStatus.RequiresChanges, true)]
    [InlineData(OrderStatus.Draft, false)]
    [InlineData(OrderStatus.Submitted, false)]
    public void EnsureResubmittable_OnlyAllowsRequiresChanges(OrderStatus status, bool allowed)
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = status;

        var exception = Record.Exception(order.EnsureResubmittable);
        Assert.Equal(allowed, exception is null);
    }

    [Fact]
    public void Resubmit_TransitionsRequiresChangesToSubmitted()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.RequiresChanges;

        order.Resubmit(Guid.NewGuid());

        Assert.Equal(OrderStatus.Submitted, order.Status);
    }

    [Fact]
    public void Subscribe_NotifiesObserverOnStatusChange()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;
        var actorId = Guid.NewGuid();
        var recorder = new RecordingObserver();
        order.Subscribe(recorder);

        order.Accept(actorId);

        var evt = Assert.Single(recorder.Events);
        Assert.Equal("Accept", evt.Action);
        Assert.Equal(OrderStatus.Submitted, evt.FromStatus);
        Assert.Equal(OrderStatus.Accepted, evt.ToStatus);
        Assert.Equal(actorId, evt.ActorId);
    }

    [Fact]
    public void Subscribe_PropagatesCommentForRequestChanges()
    {
        var order = Order.CreateDraft(Guid.NewGuid());
        order.Status = OrderStatus.Submitted;
        var recorder = new RecordingObserver();
        order.Subscribe(recorder);

        order.RequestChanges(Guid.NewGuid(), "Fix the logo resolution.");

        var evt = Assert.Single(recorder.Events);
        Assert.Equal("RequestChanges", evt.Action);
        Assert.Equal("Fix the logo resolution.", evt.Comment);
    }

    private sealed class RecordingObserver : IOrderObserver
    {
        public List<(string Action, OrderStatus? FromStatus, OrderStatus ToStatus, Guid ActorId, string? Comment)> Events { get; } = [];

        public void OnOrderEvent(Order order, string action, OrderStatus? fromStatus, OrderStatus toStatus, Guid actorId, string? comment) =>
            Events.Add((action, fromStatus, toStatus, actorId, comment));
    }
}

public sealed class QuoteTests
{
    [Fact]
    public void Create_SetsExpiryAfterTtl()
    {
        var quote = Quote.Create(Guid.NewGuid(), orderVersion: 1, pricingVersion: 1, breakdownJson: "[]", total: 10m, ttl: TimeSpan.FromMinutes(15));

        Assert.False(quote.IsExpired(quote.CreatedAt));
        Assert.False(quote.IsExpired(quote.CreatedAt.AddMinutes(14)));
        Assert.True(quote.IsExpired(quote.CreatedAt.AddMinutes(16)));
    }

    [Fact]
    public void IsExpired_ExactBoundaryIsNotExpired()
    {
        var quote = Quote.Create(Guid.NewGuid(), orderVersion: 1, pricingVersion: 1, breakdownJson: "[]", total: 10m, ttl: TimeSpan.FromMinutes(15));

        Assert.False(quote.IsExpired(quote.ExpiresAt));
        Assert.True(quote.IsExpired(quote.ExpiresAt.AddTicks(1)));
    }
}

public sealed class OrderRepeatTests
{
    private static Order BuildSubmittedSource()
    {
        var source = Order.CreateDraft(Guid.NewGuid());
        source.Number = "PF-000001";
        source.Status = OrderStatus.Submitted;
        source.Subtotal = 123.45m;
        source.Total = 150m;
        source.PricingVersion = 2;

        var item = new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = source.Id,
            VariantId = Guid.NewGuid(),
            Quantity = 250,
            FoldCount = 1,
            Total = 99.99m,
            ConfigurationSnapshotJson = "{\"productName\":\"Business card\"}",
            UnitPriceSnapshot = 0.5m,
            SetupFeeSnapshot = 10m,
            CurrentArtworkId = Guid.NewGuid()
        };
        item.Services.Add(new OrderItemService { Id = Guid.NewGuid(), ServiceOptionId = Guid.NewGuid(), ServiceSnapshotJson = "{}" });
        item.Artworks.Add(new Artwork { Id = item.CurrentArtworkId!.Value, OrderItemId = item.Id, StorageKey = "x.pdf" });
        source.Items.Add(item);

        return source;
    }

    [Fact]
    public void CreateRepeatDraft_ProducesFreshDraftForTheRequestedCustomer()
    {
        var source = BuildSubmittedSource();
        var customerId = Guid.NewGuid();

        var draft = Order.CreateRepeatDraft(source, customerId);

        Assert.NotEqual(source.Id, draft.Id);
        Assert.Equal(customerId, draft.CustomerId);
        Assert.Equal(OrderStatus.Draft, draft.Status);
        Assert.Null(draft.Number);
        Assert.Equal(1, draft.Version);
        Assert.Equal(0m, draft.Subtotal);
        Assert.Equal(0m, draft.Total);
        Assert.Null(draft.PricingVersion);
    }

    [Fact]
    public void CreateRepeatDraft_ClonesItemConfigurationOnly()
    {
        var source = BuildSubmittedSource();
        var sourceItem = source.Items[0];

        var draft = Order.CreateRepeatDraft(source, Guid.NewGuid());

        var clone = Assert.Single(draft.Items);
        Assert.NotEqual(sourceItem.Id, clone.Id);
        Assert.Equal(draft.Id, clone.OrderId);
        Assert.Equal(sourceItem.VariantId, clone.VariantId);
        Assert.Equal(sourceItem.Quantity, clone.Quantity);
        Assert.Equal(sourceItem.FoldCount, clone.FoldCount);

        var clonedService = Assert.Single(clone.Services);
        Assert.NotEqual(sourceItem.Services[0].Id, clonedService.Id);
        Assert.Equal(sourceItem.Services[0].ServiceOptionId, clonedService.ServiceOptionId);
        Assert.Null(clonedService.ServiceSnapshotJson);

        // Prototype excludes prices, snapshots and artworks (FR-14).
        Assert.Equal(0m, clone.Total);
        Assert.Null(clone.ConfigurationSnapshotJson);
        Assert.Null(clone.UnitPriceSnapshot);
        Assert.Null(clone.SetupFeeSnapshot);
        Assert.Null(clone.CurrentArtworkId);
        Assert.Empty(clone.Artworks);
    }
}


