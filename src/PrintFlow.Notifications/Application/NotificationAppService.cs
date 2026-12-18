using PrintFlow.BuildingBlocks.Errors;

namespace PrintFlow.Notifications.Application;

/// <summary>Customer-facing notification inbox (spec FR-08, endpoints `/notifications*`).</summary>
public sealed class NotificationAppService(INotificationRepository notifications)
{
    public async Task<IReadOnlyList<NotificationDto>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var items = await notifications.ListByUserAsync(userId, page, pageSize, ct);
        return items
            .Select(n => new NotificationDto(n.Id, n.OrderId, n.Type, n.Message, n.CreatedAt, n.ReadAt))
            .ToArray();
    }

    public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct = default)
    {
        var notification = await notifications.GetAsync(userId, notificationId, ct)
            ?? throw ProblemException.NotFound("NOT_FOUND", "Notification not found.");

        notification.ReadAt ??= DateTimeOffset.UtcNow;
        await notifications.SaveChangesAsync(ct);
    }
}

