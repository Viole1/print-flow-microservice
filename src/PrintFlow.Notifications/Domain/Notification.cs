namespace PrintFlow.Notifications.Domain;

/// <summary>In-app notification for the order's customer (spec table `notifications`).</summary>
public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid OrderId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }

    /// <summary>Set once the e-mail copy has been handed to the SMTP server.</summary>
    public DateTimeOffset? EmailSentAt { get; set; }
}

/// <summary>
/// Where to e-mail a customer. A local copy of the data Identity announced in <c>UserRegistered</c>,
/// so Notifications never has to call Identity.
/// </summary>
public sealed class Recipient
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}
