using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Application;

/// <summary>Small, scenario-specific storage interface for notifications and recipients (spec section 2).</summary>
public interface INotificationRepository
{
    Task<IReadOnlyList<Notification>> ListByUserAsync(Guid userId, int page, int pageSize, CancellationToken ct = default);

    Task<Notification?> GetAsync(Guid userId, Guid notificationId, CancellationToken ct = default);

    Task<Notification?> FindAsync(Guid notificationId, CancellationToken ct = default);

    Task<Recipient?> FindRecipientAsync(Guid userId, CancellationToken ct = default);

    void Add(Notification notification);

    void Add(Recipient recipient);

    Task SaveChangesAsync(CancellationToken ct = default);
}
