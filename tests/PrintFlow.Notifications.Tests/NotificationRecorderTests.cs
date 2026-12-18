using Microsoft.Extensions.Logging.Abstractions;
using PrintFlow.Contracts;
using PrintFlow.Notifications.Application;
using PrintFlow.Notifications.Domain;

namespace PrintFlow.Notifications.Tests;

public sealed class NotificationRecorderTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();

    private readonly InMemoryNotificationRepository _repository = new();
    private readonly FakeEmailSender _email = new();
    private readonly NotificationRecorder _recorder;

    public NotificationRecorderTests() =>
        _recorder = new NotificationRecorder(_repository, _email, NullLogger<NotificationRecorder>.Instance);

    [Fact]
    public async Task Event_CreatesNotification_AndSendsEmailToKnownRecipient()
    {
        _repository.Add(new Recipient { UserId = CustomerId, Email = "ana@example.com", DisplayName = "Ana" });

        await _recorder.RecordAsync(Submitted());

        var notification = Assert.Single(_repository.Notifications);
        Assert.Equal("Order PF-000001 was submitted.", notification.Message);
        Assert.NotNull(notification.EmailSentAt);

        var mail = Assert.Single(_email.Sent);
        Assert.Equal("ana@example.com", mail.ToAddress);
        Assert.Contains("PF-000001", mail.Subject);
    }

    [Fact]
    public async Task RedeliveredEvent_DoesNotDuplicateNotificationOrEmail()
    {
        _repository.Add(new Recipient { UserId = CustomerId, Email = "ana@example.com", DisplayName = "Ana" });
        var message = Submitted();

        await _recorder.RecordAsync(message);
        await _recorder.RecordAsync(message);

        Assert.Single(_repository.Notifications);
        Assert.Single(_email.Sent);
    }

    [Fact]
    public async Task UnknownRecipient_KeepsInAppNotification_WithoutEmail()
    {
        await _recorder.RecordAsync(Submitted());

        var notification = Assert.Single(_repository.Notifications);
        Assert.Null(notification.EmailSentAt);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task SmtpFailure_KeepsNotification_AndTheRetrySendsTheEmail()
    {
        _repository.Add(new Recipient { UserId = CustomerId, Email = "ana@example.com", DisplayName = "Ana" });
        var message = Submitted();

        _email.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _recorder.RecordAsync(message));
        Assert.Null(Assert.Single(_repository.Notifications).EmailSentAt);

        _email.Fail = false;
        await _recorder.RecordAsync(message);

        Assert.NotNull(Assert.Single(_repository.Notifications).EmailSentAt);
        Assert.Single(_email.Sent);
    }

    [Fact]
    public async Task RequestChanges_IncludesOperatorComment()
    {
        await _recorder.RecordAsync(Submitted() with { Action = "RequestChanges", ToStatus = "RequiresChanges", Comment = "Send a bleed-safe file." });

        Assert.Equal("Order PF-000001 requires changes: Send a bleed-safe file.", Assert.Single(_repository.Notifications).Message);
    }

    [Fact]
    public async Task UserRegistered_StoresRecipient_AndUpdatesItOnRepeat()
    {
        var registrar = new RecipientRegistrar(_repository);
        var userId = Guid.NewGuid();

        await registrar.RegisterAsync(new UserRegistered(userId, "a@example.com", "A", DateTimeOffset.UtcNow));
        await registrar.RegisterAsync(new UserRegistered(userId, "b@example.com", "B", DateTimeOffset.UtcNow));

        var recipient = await _repository.FindRecipientAsync(userId);
        Assert.Equal("b@example.com", recipient!.Email);
        Assert.Single(_repository.Recipients);
    }

    private static OrderStatusChanged Submitted() => new(
        Guid.NewGuid(), Guid.NewGuid(), "PF-000001", CustomerId, CustomerId,
        "Submit", "Draft", "Submitted", null, DateTimeOffset.UtcNow);

    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public bool Fail { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (Fail)
            {
                throw new InvalidOperationException("SMTP server unreachable");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryNotificationRepository : INotificationRepository
    {
        public List<Notification> Notifications { get; } = [];
        public List<Recipient> Recipients { get; } = [];

        public Task<IReadOnlyList<Notification>> ListByUserAsync(Guid userId, int page, int pageSize, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Notification>>(Notifications.Where(n => n.UserId == userId).ToArray());

        public Task<Notification?> GetAsync(Guid userId, Guid notificationId, CancellationToken ct = default) =>
            Task.FromResult(Notifications.FirstOrDefault(n => n.Id == notificationId && n.UserId == userId));

        public Task<Notification?> FindAsync(Guid notificationId, CancellationToken ct = default) =>
            Task.FromResult(Notifications.FirstOrDefault(n => n.Id == notificationId));

        public Task<Recipient?> FindRecipientAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult(Recipients.FirstOrDefault(r => r.UserId == userId));

        public void Add(Notification notification) => Notifications.Add(notification);

        public void Add(Recipient recipient) => Recipients.Add(recipient);

        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
