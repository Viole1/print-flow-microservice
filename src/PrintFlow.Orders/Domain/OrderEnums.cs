namespace PrintFlow.Orders.Domain;

public enum OrderStatus
{
    Draft,
    Submitted,
    Accepted,
    RequiresChanges,
    InProduction,
    Ready,
    Completed,
    Cancelled
}

public enum FulfillmentMethod
{
    Pickup,
    Delivery
}
