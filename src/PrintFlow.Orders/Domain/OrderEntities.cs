using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain.States;
using System.Linq;

namespace PrintFlow.Orders.Domain;

/// <summary>Required for the <see cref="FulfillmentMethod.Delivery"/> fulfillment method (spec section 7).</summary>
public sealed class DeliveryAddress
{
    public string Recipient { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string AddressLine { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
}

public sealed class Order
{
    public Guid Id { get; set; }
    public string? Number { get; set; }
    public Guid CustomerId { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Draft;
    public bool IsUrgent { get; set; }
    public FulfillmentMethod FulfillmentMethod { get; set; } = FulfillmentMethod.Pickup;
    public DeliveryAddress? DeliveryAddress { get; set; }
    public string? PromoCode { get; set; }
    public string Currency { get; set; } = "EUR";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal UrgencyFee { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal Total { get; set; }
    public int? PricingVersion { get; set; }

    public long Version { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public List<OrderItem> Items { get; set; } = [];

    /// <summary>Transient per-use-case subscribers (spec section 6, pattern 11); never persisted.</summary>
    private readonly List<IOrderObserver> _observers = [];

    private OrderState CurrentState => OrderStateFactory.Get(Status);

    public static Order CreateDraft(Guid customerId)
    {
        var now = DateTimeOffset.UtcNow;
        return new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Status = OrderStatus.Draft,
            Currency = "EUR",
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1
        };
    }

    /// <summary>
    /// Prototype (spec section 6, pattern 3): clones another order's item configurations into a
    /// brand-new Draft, explicitly excluding ids, prices, snapshots, artworks and history
    /// </summary>
    public static Order CreateRepeatDraft(Order source, Guid customerId)
    {
        var draft = CreateDraft(customerId);
        foreach (var item in source.Items)
        {
            var clone = item.CloneForRepeat();
            clone.OrderId = draft.Id;
            draft.Items.Add(clone);
        }
        return draft;
    }

    /// <summary>Registers an observer for the remainder of this unit of work (spec pattern 11).</summary>
    public void Subscribe(IOrderObserver observer) => _observers.Add(observer);

    private void Notify(string action, OrderStatus? fromStatus, Guid actorId, string? comment)
    {
        foreach (var observer in _observers)
        {
            observer.OnOrderEvent(this, action, fromStatus, Status, actorId, comment);
        }
    }

    public void EnsureEditable()
    {
        if (!CurrentState.CanEditDraft)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be edited.");
        }
    }

    public void EnsureArtworkReplaceable()
    {
        if (!CurrentState.CanReplaceArtwork)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Artwork cannot be changed while the order is in status '{Status}'.");
        }
    }

    public void CheckVersion(long expectedVersion)
    {
        if (Version != expectedVersion)
        {
            throw new DomainValidationException(
                DomainErrorCodes.OrderVersionConflict,
                "The order was modified by another request. Reload and try again.");
        }
    }

    public void EnsureArtworksComplete()
    {
        if (Items.Count == 0 || Items.Any(i => i.CurrentArtworkId is null))
        {
            throw new DomainValidationException(
                DomainErrorCodes.ArtworkRequired,
                "Every item must have an uploaded artwork.");
        }
    }

    /// <summary>Draft, Submitted and RequiresChanges can be cancelled by the customer (spec section 5).</summary>
    public void EnsureCancellable()
    {
        if (!CurrentState.CanCancel)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be cancelled.");
        }
    }

    public void EnsureSubmittable()
    {
        if (!CurrentState.CanSubmit)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be submitted.");
        }
    }

    public void EnsureResubmittable()
    {
        if (!CurrentState.CanResubmit)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be resubmitted.");
        }
    }

    public void EnsureAcceptable()
    {
        if (!CurrentState.CanAccept)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be accepted.");
        }
    }

    public void EnsureRequestChangesAllowed()
    {
        if (!CurrentState.CanRequestChanges)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Changes cannot be requested while the order is in status '{Status}'.");
        }
    }

    public void EnsureStartProductionAllowed()
    {
        if (!CurrentState.CanStartProduction)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Production cannot start while the order is in status '{Status}'.");
        }
    }

    public void EnsureMarkReadyAllowed()
    {
        if (!CurrentState.CanMarkReady)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be marked ready.");
        }
    }

    public void EnsureCompleteAllowed()
    {
        if (!CurrentState.CanComplete)
        {
            throw new DomainValidationException(
                DomainErrorCodes.InvalidStateTransition,
                $"Order in status '{Status}' cannot be completed.");
        }
    }

    /// <summary>Fixes the order number (first submission only) and moves Draft -> Submitted.</summary>
    public void MarkSubmitted(string number, Guid actorId)
    {
        var from = Status;
        Number ??= number;
        Status = OrderStatus.Submitted;
        SubmittedAt = DateTimeOffset.UtcNow;
        Touch();
        Notify("Submit", from, actorId, null);
    }

    /// <summary>RequiresChanges -> Submitted after the customer replaced artwork (spec FR-12); no re-pricing.</summary>
    public void Resubmit(Guid actorId)
    {
        var from = Status;
        Status = OrderStatus.Submitted;
        SubmittedAt = DateTimeOffset.UtcNow;
        Touch();
        Notify("Resubmit", from, actorId, null);
    }

    public void MarkCancelled(Guid actorId, string? comment = null)
    {
        var from = Status;
        Status = OrderStatus.Cancelled;
        Touch();
        Notify("Cancel", from, actorId, comment);
    }

    public void Accept(Guid actorId)
    {
        var from = Status;
        Status = OrderStatus.Accepted;
        Touch();
        Notify("Accept", from, actorId, null);
    }

    public void RequestChanges(Guid actorId, string comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new DomainValidationException(DomainErrorCodes.CommentRequired, "A comment is required when requesting changes.");
        }

        var from = Status;
        Status = OrderStatus.RequiresChanges;
        Touch();
        Notify("RequestChanges", from, actorId, comment);
    }

    public void StartProduction(Guid actorId)
    {
        var from = Status;
        Status = OrderStatus.InProduction;
        Touch();
        Notify("StartProduction", from, actorId, null);
    }

    public void MarkReady(Guid actorId)
    {
        var from = Status;
        Status = OrderStatus.Ready;
        Touch();
        Notify("MarkReady", from, actorId, null);
    }

    public void Complete(Guid actorId)
    {
        var from = Status;
        Status = OrderStatus.Completed;
        CompletedAt = DateTimeOffset.UtcNow;
        Touch();
        Notify("Complete", from, actorId, null);
    }

    public void Touch()
    {
        Version++;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public sealed class OrderItem
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    public int? FoldCount { get; set; }

    public string? ConfigurationSnapshotJson { get; set; }
    public decimal? UnitPriceSnapshot { get; set; }
    public decimal? SetupFeeSnapshot { get; set; }

    /// <summary>Last computed price for display while editing the draft (not a fixed snapshot yet).</summary>
    public decimal Total { get; set; }

    public Guid? CurrentArtworkId { get; set; }

    public Order? Order { get; set; }
    public List<OrderItemService> Services { get; set; } = [];
    public List<Artwork> Artworks { get; set; } = [];

    /// <summary>Fixes the configuration/price snapshot at submission time; never called again afterwards.</summary>
    public void Snapshot(string configurationJson, decimal unitPrice, decimal setupFee)
    {
        ConfigurationSnapshotJson = configurationJson;
        UnitPriceSnapshot = unitPrice;
        SetupFeeSnapshot = setupFee;
    }

    /// <summary>Prototype (spec pattern 3): copies only the configuration (variant/quantity/fold/services)
    /// into a fresh item with a new id; price, snapshot and artwork fields are intentionally left unset.</summary>
    public OrderItem CloneForRepeat() => new()
    {
        Id = Guid.NewGuid(),
        VariantId = VariantId,
        Quantity = Quantity,
        FoldCount = FoldCount,
        Services = Services.Select(s => new OrderItemService { Id = Guid.NewGuid(), ServiceOptionId = s.ServiceOptionId }).ToList()
    };
}

public sealed class OrderItemService
{
    public Guid Id { get; set; }
    public Guid OrderItemId { get; set; }
    public Guid ServiceOptionId { get; set; }
    public string? ServiceSnapshotJson { get; set; }
}

public sealed class Artwork
{
    public Guid Id { get; set; }
    public Guid OrderItemId { get; set; }
    public Guid UploadedBy { get; set; }
    public string OriginalName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Server-side price quote for a draft order (spec section 4 "Фиксация расчёта"): pins the
/// order/pricing versions and a serialized breakdown for 15 minutes. Submission re-validates
/// against the live order/pricing versions before consuming it.
/// </summary>
public sealed class Quote
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public long OrderVersion { get; set; }
    public int PricingVersion { get; set; }
    public string BreakdownJson { get; set; } = "[]";
    public decimal Total { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }

    public static Quote Create(Guid orderId, long orderVersion, int pricingVersion, string breakdownJson, decimal total, TimeSpan ttl)
    {
        var now = DateTimeOffset.UtcNow;
        return new Quote
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            OrderVersion = orderVersion,
            PricingVersion = pricingVersion,
            BreakdownJson = breakdownJson,
            Total = total,
            CreatedAt = now,
            ExpiresAt = now + ttl
        };
    }

    public bool IsExpired(DateTimeOffset now) => now > ExpiresAt;
}

/// <summary>Persisted, immutable copy of a price line fixed at submission (spec section 7 `price_lines`).</summary>
public sealed class OrderPriceLine
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid? OrderItemId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>
/// Idempotency ledger for mutating checkout operations (submit/cancel/repeat, spec section 8/9
/// NFR-03): replaying the same (user, operation, key) with the same request returns the stored
/// response; a different request with the same key is a conflict.
/// </summary>
public sealed class IdempotencyRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int ResponseStatus { get; set; }
    public string ResponseJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}


