namespace WorkerMarketplace.Application.Notifications;

/// <summary>One entry of GET /notifications.</summary>
public sealed record NotificationItem(Guid NotificationId, string Type, string Side, string Title, string Body,
    Guid? BookingId, Guid? CaseId, string? DeepLink, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

/// <summary>GET /notifications: a page, and how many are unread in total.</summary>
public sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, string? NextCursor, int UnreadCount);

/// <summary>POST /notifications/read-all; without an id every unread one is marked.</summary>
public sealed record ReadAllRequest(Guid? UpToNotificationId);

public sealed record ReadAllResult(int MarkedCount);
