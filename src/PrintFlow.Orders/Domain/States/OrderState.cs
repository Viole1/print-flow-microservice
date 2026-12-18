namespace PrintFlow.Orders.Domain.States;

/// <summary>
/// State (spec section 6, pattern 9): each <see cref="OrderStatus"/> is represented by a
/// stateless singleton that answers "what is allowed from here", so <see cref="Order"/>'s guard
/// methods delegate to <see cref="OrderStateFactory.Get"/> instead of switching on the enum.
/// The enum itself is kept as the persisted column (spec section 7); the state objects are a
/// pure in-memory behavioral layer over it.
/// </summary>
public abstract class OrderState
{
    public abstract OrderStatus Status { get; }

    /// <summary>Order fields and items can be freely edited (spec FR-04).</summary>
    public virtual bool CanEditDraft => false;

    /// <summary>A new or replacement artwork can be uploaded (spec FR-05/FR-12).</summary>
    public virtual bool CanReplaceArtwork => false;

    /// <summary>The customer can cancel the order (spec section 5).</summary>
    public virtual bool CanCancel => false;

    /// <summary>The customer can request a quote and submit for the first time (spec FR-07).</summary>
    public virtual bool CanSubmit => false;

    /// <summary>The customer can resubmit after an operator requested changes (spec FR-12).</summary>
    public virtual bool CanResubmit => false;

    public virtual bool CanAccept => false;
    public virtual bool CanRequestChanges => false;
    public virtual bool CanStartProduction => false;
    public virtual bool CanMarkReady => false;
    public virtual bool CanComplete => false;
}

public sealed class DraftState : OrderState
{
    public override OrderStatus Status => OrderStatus.Draft;
    public override bool CanEditDraft => true;
    public override bool CanReplaceArtwork => true;
    public override bool CanCancel => true;
    public override bool CanSubmit => true;
}

public sealed class SubmittedState : OrderState
{
    public override OrderStatus Status => OrderStatus.Submitted;
    public override bool CanCancel => true;
    public override bool CanAccept => true;
    public override bool CanRequestChanges => true;
}

public sealed class RequiresChangesState : OrderState
{
    public override OrderStatus Status => OrderStatus.RequiresChanges;
    public override bool CanReplaceArtwork => true;
    public override bool CanCancel => true;
    public override bool CanResubmit => true;
}

public sealed class AcceptedState : OrderState
{
    public override OrderStatus Status => OrderStatus.Accepted;
    public override bool CanStartProduction => true;
}

public sealed class InProductionState : OrderState
{
    public override OrderStatus Status => OrderStatus.InProduction;
    public override bool CanMarkReady => true;
}

public sealed class ReadyState : OrderState
{
    public override OrderStatus Status => OrderStatus.Ready;
    public override bool CanComplete => true;
}

public sealed class CompletedState : OrderState
{
    public override OrderStatus Status => OrderStatus.Completed;
}

public sealed class CancelledState : OrderState
{
    public override OrderStatus Status => OrderStatus.Cancelled;
}

public static class OrderStateFactory
{
    private static readonly Dictionary<OrderStatus, OrderState> States = new()
    {
        [OrderStatus.Draft] = new DraftState(),
        [OrderStatus.Submitted] = new SubmittedState(),
        [OrderStatus.RequiresChanges] = new RequiresChangesState(),
        [OrderStatus.Accepted] = new AcceptedState(),
        [OrderStatus.InProduction] = new InProductionState(),
        [OrderStatus.Ready] = new ReadyState(),
        [OrderStatus.Completed] = new CompletedState(),
        [OrderStatus.Cancelled] = new CancelledState()
    };

    public static OrderState Get(OrderStatus status) => States[status];
}

