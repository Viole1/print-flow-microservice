namespace PrintFlow.Notifications.Application;

public sealed record NotificationDto(
    Guid Id,
    Guid OrderId,
    string Type,
    string Message,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);
