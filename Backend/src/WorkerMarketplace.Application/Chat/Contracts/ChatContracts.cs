namespace WorkerMarketplace.Application.Chat.Contracts;

/// <summary>One row of GET /messages/threads.</summary>
public sealed record ChatThread(Guid BookingId, string BookingNumber, string Side, ChatCounterpart Counterpart,
    ChatServiceRef Service, DateTime SlotStartUtc, ChatLastMessage LastMessage, int UnreadCount, string ChatState);

public sealed record ChatCounterpart(string DisplayName);

public sealed record ChatServiceRef(string Name);

/// <summary>The newest message of a chat; <c>Preview</c> is the text cut to 80 characters (empty for a photo on its own).</summary>
public sealed record ChatLastMessage(string Preview, bool HasPhoto, DateTime SentAtUtc, bool FromMe);

public sealed record ChatThreadPage(IReadOnlyList<ChatThread> Items, string? NextCursor);

/// <summary>A message as the reader sees it. The photo comes with a short-lived link, as on cases.</summary>
public sealed record ChatMessageView(Guid MessageId, Guid ClientMessageId, string SenderRole, bool FromMe,
    string? Body, ChatPhoto? Photo, DateTime SentAtUtc, bool ReportedByMe);

public sealed record ChatPhoto(Guid FileId, string Url, DateTime ExpiresAtUtc);

/// <summary>
/// GET /bookings/{id}/messages: newest first. <c>ReadByOthersUpTo</c> is the newest message the other side has seen
/// (for "seen" ticks); <c>ReadOnlyFromUtc</c> says when writing stopped or will stop. <c>Counterpart</c> is the other
/// side as in the thread list.
/// </summary>
public sealed record ChatMessagePage(IReadOnlyList<ChatMessageView> Items, string? NextCursor, string ChatState,
    Guid? LastReadMessageId, Guid? ReadByOthersUpTo, DateTime? ReadOnlyFromUtc, string BookingNumber,
    ChatCounterpart Counterpart);

/// <summary>POST /bookings/{id}/messages: some text, one photo, or both.</summary>
public sealed record SendChatMessageRequest(Guid ClientMessageId, string? Body, Guid? UploadId);

/// <summary>POST /bookings/{id}/messages/read.</summary>
public sealed record MarkChatReadRequest(Guid LastReadMessageId);

/// <summary>POST /messages/{id}/report.</summary>
public sealed record ReportChatMessageRequest(string ReasonCode, string? Note);

public sealed record ChatMessageReported(Guid MessageId, DateTime ReportedAtUtc);

/// <summary>The reasons offered when reporting a message (list <c>message-report</c>).</summary>
public sealed record ChatReportReason(string Code, string Label, bool RequiresText);
