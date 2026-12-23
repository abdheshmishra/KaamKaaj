namespace WorkerMarketplace.Core.Communication;

/// <summary>
/// com.ConversationMembers — how far one person has read a booking chat. Written the first time they send or read;
/// whether they still belong to the chat is checked against the booking every time (D-100).
/// </summary>
public sealed class ConversationMember
{
    public long ConversationId { get; set; }
    public long UserId { get; set; }
    public ChatMemberRole MemberRole { get; set; }

    /// <summary>The newest message (com.Messages.Id) they have seen; null when none yet.</summary>
    public long? LastReadMessageId { get; set; }
}
