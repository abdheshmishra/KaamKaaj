using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Communication;

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations", CommunicationTables.Schema);
        builder.HasKey(x => x.Id);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasIndex(x => x.BookingId).IsUnique().HasDatabaseName("UX_Conversations_BookingId");
    }
}

internal sealed class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.ToTable("ConversationMembers", CommunicationTables.Schema,
            t => t.HasEnumCheck<ChatMemberRole>(nameof(ConversationMember.MemberRole)));
        builder.HasKey(x => new { x.ConversationId, x.UserId });
        builder.Property(x => x.MemberRole).IsEnumText();
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<ChatMessage>().WithMany().HasForeignKey(x => x.LastReadMessageId);
        builder.HasIndex(x => x.UserId).HasDatabaseName("IX_ConversationMembers_UserId");
    }
}

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("Messages", CommunicationTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(CommunicationTables.Schema, "Messages").TriggerName);

            // Some text, one photo, or both (UX-36).
            t.HasCheck("Content", "[Body] IS NOT NULL OR [FileId] IS NOT NULL");

            // A report records who, when and why together.
            t.HasCheck("Report", "([ReportedAt] IS NULL AND [ReportedByUserId] IS NULL AND [ReportReasonCodeId] IS NULL)"
                                 + " OR ([ReportedAt] IS NOT NULL AND [ReportedByUserId] IS NOT NULL AND [ReportReasonCodeId] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Messages_PublicId");
        builder.Property(x => x.Body).HasMaxLength(2000);
        builder.Property(x => x.ReportNote).HasMaxLength(500);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.SenderUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ReportedByUserId);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.FileId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.ReportReasonCodeId);

        // A retried send with the same id finds the first one (FR-COMM-002).
        builder.HasIndex(x => new { x.SenderUserId, x.ClientMessageId }).IsUnique()
            .HasDatabaseName("UX_Messages_SenderUserId_ClientMessageId");
        builder.HasIndex(x => new { x.ConversationId, x.Id }).HasDatabaseName("IX_Messages_ConversationId_Id");
        builder.HasIndex(x => x.FileId).IsUnique().HasFilter("[FileId] IS NOT NULL").HasDatabaseName("UX_Messages_FileId");
    }
}
