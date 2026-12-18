using Microsoft.Extensions.Logging;
using PrintFlow.Contracts;
using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Application;

/// <summary>
/// Turns an <see cref="OrderStatusChanged"/> event from the Orders service into the customer's
/// in-app notification and an e-mail copy sent through SMTP. Redelivery-safe: the event id is the
/// notification id, so a redelivered event creates nothing twice and only retries an e-mail that
/// has not been sent yet.
/// </summary>
public sealed class NotificationRecorder(
    INotificationRepository notifications,
    IEmailSender email,
    ILogger<NotificationRecorder> logger)
{
    public async Task RecordAsync(OrderStatusChanged message, CancellationToken ct = default)
    {
        var notification = await notifications.FindAsync(message.EventId, ct);
        if (notification is null)
        {
            notification = new Notification
            {
                Id = message.EventId,
                UserId = message.CustomerId,
                OrderId = message.OrderId,
                Type = message.Action,
                Message = BuildMessage(message),
                CreatedAt = message.OccurredAt
            };
            notifications.Add(notification);
            await notifications.SaveChangesAsync(ct);
        }

        if (notification.EmailSentAt is not null)
        {
            return;
        }

        var recipient = await notifications.FindRecipientAsync(message.CustomerId, ct);
        if (recipient is null)
        {
            logger.LogWarning("No e-mail address known for customer {CustomerId}; skipping e-mail for event {EventId}",
                message.CustomerId, message.EventId);
            return;
        }

        var label = message.OrderNumber ?? message.OrderId.ToString();
        await email.SendAsync(new EmailMessage(
            recipient.Email,
            recipient.DisplayName,
            $"PrintFlow: order {label}",
            $"Hello {recipient.DisplayName},\n\n{notification.Message}\n\nPrintFlow"), ct);

        notification.EmailSentAt = DateTimeOffset.UtcNow;
        await notifications.SaveChangesAsync(ct);
    }

    private static string BuildMessage(OrderStatusChanged message)
    {
        var label = message.OrderNumber ?? message.OrderId.ToString();
        return message.Action switch
        {
            "Submit" => $"Order {label} was submitted.",
            "Resubmit" => $"Order {label} was resubmitted.",
            "Cancel" => $"Order {label} was cancelled.",
            "Accept" => $"Order {label} was accepted.",
            "RequestChanges" => $"Order {label} requires changes: {message.Comment}",
            "StartProduction" => $"Order {label} is now in production.",
            "MarkReady" => $"Order {label} is ready.",
            "Complete" => $"Order {label} was completed.",
            _ => $"Order {label} status changed to {message.ToStatus}."
        };
    }
}
