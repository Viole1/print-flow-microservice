using Microsoft.EntityFrameworkCore;
using PrintFlow.Notifications.Application;
using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Infrastructure;

public sealed class EfNotificationRepository(NotificationsDbContext db) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> ListByUserAsync(Guid userId, int page, int pageSize, CancellationToken ct = default) =>
        await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

    public Task<Notification?> GetAsync(Guid userId, Guid notificationId, CancellationToken ct = default) =>
        db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);

    public Task<Notification?> FindAsync(Guid notificationId, CancellationToken ct = default) =>
        db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId, ct);

    public Task<Recipient?> FindRecipientAsync(Guid userId, CancellationToken ct = default) =>
        db.Recipients.FirstOrDefaultAsync(r => r.UserId == userId, ct);

    public void Add(Notification notification) => db.Notifications.Add(notification);

    public void Add(Recipient recipient) => db.Recipients.Add(recipient);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
