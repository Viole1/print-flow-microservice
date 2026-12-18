using PrintFlow.Contracts;
using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Application;

/// <summary>Keeps the local recipient list up to date from Identity's <see cref="UserRegistered"/> events.</summary>
public sealed class RecipientRegistrar(INotificationRepository notifications)
{
    public async Task RegisterAsync(UserRegistered message, CancellationToken ct = default)
    {
        var existing = await notifications.FindRecipientAsync(message.UserId, ct);
        if (existing is null)
        {
            notifications.Add(new Recipient { UserId = message.UserId, Email = message.Email, DisplayName = message.DisplayName });
        }
        else
        {
            existing.Email = message.Email;
            existing.DisplayName = message.DisplayName;
        }

        await notifications.SaveChangesAsync(ct);
    }
}
