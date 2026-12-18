namespace PrintFlow.Notifications.Application;

public sealed record EmailMessage(string ToAddress, string ToName, string Subject, string Body);

/// <summary>
/// Port to the outside world's mail server. The adapter (<c>SmtpEmailSender</c>) talks real SMTP;
/// it throws when the server cannot be reached, so the message broker redelivers the event.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
