using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Payments;

/// <summary>Shared settings for the money tables (schema "pay").</summary>
internal static class PaymentTables
{
    public const string Schema = "pay";
    public const string ReceiptNumberSequence = "ReceiptNumberSeq";
    public const long FirstReceiptNumber = 10001;
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<PaymentPurpose>(nameof(Payment.Purpose));
            t.HasEnumCheck<PaymentMethod>(nameof(Payment.Method));
            t.HasEnumCheck<PaymentGateway>(nameof(Payment.Gateway), nullable: true);
            t.HasEnumCheck<PaymentStatus>(nameof(Payment.Status));
            t.HasCheck(nameof(Payment.Amount), "[Amount] > 0");

            // Online items name their payment company; cash items have none and are never "verified".
            t.HasCheck("MethodGateway", "([Method] = 'Online' AND [Gateway] IS NOT NULL)"
                                        + " OR ([Method] = 'Cash' AND [Gateway] IS NULL AND [VerifiedAt] IS NULL)");

            // Cash recorded and confirmed come with who / when.
            t.HasCheck("CashRecorded", "([CashRecordedAmount] IS NULL AND [CashRecordedByUserId] IS NULL AND [CashRecordedAt] IS NULL)"
                                       + " OR ([CashRecordedAmount] > 0 AND [CashRecordedByUserId] IS NOT NULL AND [CashRecordedAt] IS NOT NULL)");
            t.HasCheck("CustomerConfirmed", "([CustomerConfirmedAmount] IS NULL AND [CustomerConfirmedAt] IS NULL)"
                                            + " OR ([CustomerConfirmedAmount] > 0 AND [CustomerConfirmedAt] IS NOT NULL)");

            // A paid item always has its receipt number and the time it was paid.
            t.HasCheck("Paid", "[Status] IN ('Pending', 'Failed', 'CashMismatch')"
                               + " OR ([ReceiptNumber] IS NOT NULL AND [PaidAt] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Payments_PublicId");
        builder.Property(x => x.Purpose).IsEnumText();
        builder.Property(x => x.Method).IsEnumText();
        builder.Property(x => x.Gateway).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.CashRecordedAmount).HasPrecision(18, 2);
        builder.Property(x => x.CustomerConfirmedAmount).HasPrecision(18, 2);
        builder.Property(x => x.IdempotencyKey).IsCode(64);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasDatabaseName("UX_Payments_IdempotencyKey");
        builder.Property(x => x.ReceiptNumber).IsCode(20);
        builder.HasIndex(x => x.ReceiptNumber).IsUnique().HasFilter("[ReceiptNumber] IS NOT NULL")
            .HasDatabaseName("UX_Payments_ReceiptNumber");
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CashRecordedByUserId);

        // One live item per booking and purpose: a second "what is owed" can't appear by accident.
        builder.HasIndex(x => new { x.BookingId, x.Purpose }).IsUnique()
            .HasFilter("[Status] IN ('Pending', 'Paid', 'CashMismatch')")
            .HasDatabaseName("UX_Payments_BookingId_Purpose_Live");
    }
}

internal sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions", PaymentTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(PaymentTables.Schema, "PaymentTransactions").TriggerName);
            t.HasEnumCheck<PaymentTransactionKind>(nameof(PaymentTransaction.Kind));
            t.HasEnumCheck<PaymentGateway>(nameof(PaymentTransaction.Gateway));
            t.HasCheck(nameof(PaymentTransaction.PayloadJson), "[PayloadJson] IS NULL OR ISJSON([PayloadJson]) = 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).IsEnumText();
        builder.Property(x => x.Gateway).IsEnumText();
        builder.Property(x => x.GatewayReference).IsCode(100);
        builder.Property(x => x.Status).IsCode(30);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId);

        // A repeated callback or check with the same company reference is stored once (FR-PAY-004).
        builder.HasIndex(x => new { x.Gateway, x.GatewayReference, x.Kind }).IsUnique()
            .HasFilter("[GatewayReference] IS NOT NULL")
            .HasDatabaseName("UX_PaymentTransactions_Gateway_Reference_Kind");
        builder.HasIndex(x => x.PaymentId).HasDatabaseName("IX_PaymentTransactions_PaymentId");
    }
}

internal sealed class LedgerAccountConfiguration : IEntityTypeConfiguration<LedgerAccount>
{
    public void Configure(EntityTypeBuilder<LedgerAccount> builder)
    {
        builder.ToTable("LedgerAccounts", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<LedgerAccountType>(nameof(LedgerAccount.AccountType));

            // Provider accounts belong to one provider; platform accounts to none.
            t.HasCheck("Owner", "([AccountType] IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider')"
                                + " AND [ProviderId] IS NOT NULL)"
                                + " OR ([AccountType] NOT IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider')"
                                + " AND [ProviderId] IS NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AccountType).IsEnumText();
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);

        // One account per type and provider; one of each platform account (SQL Server treats the empty provider
        // as equal in a unique index).
        builder.HasIndex(x => new { x.AccountType, x.ProviderId }).IsUnique()
            .HasDatabaseName("UX_LedgerAccounts_AccountType_ProviderId");
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries", PaymentTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(PaymentTables.Schema, "LedgerEntries").TriggerName);

            // Each line is a debit or a credit, never both, never nothing, never negative.
            t.HasCheck("DebitCredit", "[Debit] >= 0 AND [Credit] >= 0 AND ([Debit] = 0 OR [Credit] = 0) AND [Debit] + [Credit] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_LedgerEntries_PublicId");
        builder.Property(x => x.Debit).HasPrecision(18, 2);
        builder.Property(x => x.Credit).HasPrecision(18, 2);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.HasOne<LedgerAccount>().WithMany().HasForeignKey(x => x.AccountId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId);
        builder.HasOne<Refund>().WithMany().HasForeignKey(x => x.RefundId);
        builder.HasOne<Payout>().WithMany().HasForeignKey(x => x.PayoutId);
        builder.HasOne<CashCommissionSettlement>().WithMany().HasForeignKey(x => x.SettlementId);
        builder.HasOne<LedgerEntry>().WithMany().HasForeignKey(x => x.ReversesEntryId);

        // A line can be reversed only once.
        builder.HasIndex(x => x.ReversesEntryId).IsUnique().HasFilter("[ReversesEntryId] IS NOT NULL")
            .HasDatabaseName("UX_LedgerEntries_ReversesEntryId");
        builder.HasIndex(x => new { x.AccountId, x.PostedAt }).HasDatabaseName("IX_LedgerEntries_AccountId_PostedAt");
        builder.HasIndex(x => x.JournalId).HasDatabaseName("IX_LedgerEntries_JournalId");
        builder.HasIndex(x => x.BookingId).HasDatabaseName("IX_LedgerEntries_BookingId");
    }
}

internal sealed class CommissionConfiguration : IEntityTypeConfiguration<Commission>
{
    public void Configure(EntityTypeBuilder<Commission> builder)
    {
        builder.ToTable("Commissions", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<CommissionCollection>(nameof(Commission.CollectionMethod));
            t.HasEnumCheck<CommissionStatus>(nameof(Commission.Status));
            t.HasCheck("Amounts", "[GrossAmount] >= 0 AND [CommissionAmount] >= 0 AND [NetAmount] = [GrossAmount] - [CommissionAmount]");
            t.HasCheck(nameof(Commission.CommissionPercent), "[CommissionPercent] BETWEEN 0 AND 100");
        });
        builder.HasKey(x => x.BookingId);
        builder.Property(x => x.BookingId).ValueGeneratedNever();
        builder.Property(x => x.CommissionPercent).HasPrecision(5, 2);
        builder.Property(x => x.GrossAmount).HasPrecision(18, 2);
        builder.Property(x => x.CommissionAmount).HasPrecision(18, 2);
        builder.Property(x => x.NetAmount).HasPrecision(18, 2);
        builder.Property(x => x.CollectionMethod).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.HasOne<Booking>().WithOne().HasForeignKey<Commission>(x => x.BookingId);
    }
}

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<RefundMethod>(nameof(Refund.Method));
            t.HasEnumCheck<RefundStatus>(nameof(Refund.Status));
            t.HasEnumCheck<FaultParty>(nameof(Refund.FaultParty));
            t.HasCheck(nameof(Refund.Amount), "[Amount] > 0");
            t.HasCheck("Approved", "([ApprovedByUserId] IS NULL AND [ApprovedAt] IS NULL)"
                                   + " OR ([ApprovedByUserId] IS NOT NULL AND [ApprovedAt] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Refunds_PublicId");
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Method).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.FaultParty).IsEnumText();
        builder.Property(x => x.ManualTransferRef).IsCode(100);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<SupportCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.ReasonCodeId);
        builder.HasIndex(x => x.PaymentId).HasDatabaseName("IX_Refunds_PaymentId");
    }
}

internal sealed class PayoutRunConfiguration : IEntityTypeConfiguration<PayoutRun>
{
    public void Configure(EntityTypeBuilder<PayoutRun> builder)
    {
        builder.ToTable("PayoutRuns", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<PayoutRunStatus>(nameof(PayoutRun.Status));
            // A run covers one week, Friday to Thursday (FR-PAY-022).
            t.HasCheck("Week", "DATEDIFF(day, [PeriodStart], [PeriodEnd]) = 6");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_PayoutRuns_PublicId");
        // One live run per week; a cancelled draft doesn't count, so the week can be prepared again (D-123).
        builder.HasIndex(x => new { x.PeriodStart, x.PeriodEnd }).IsUnique().HasDatabaseName("UX_PayoutRuns_Period")
            .HasFilter("[Status] <> 'Cancelled'");
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId);
    }
}

internal sealed class PayoutConfiguration : IEntityTypeConfiguration<Payout>
{
    public void Configure(EntityTypeBuilder<Payout> builder)
    {
        builder.ToTable("Payouts", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<PayoutStatus>(nameof(Payout.Status));
            t.HasCheck(nameof(Payout.Amount), "[Amount] = [GrossPayable] - [CashCommissionDeducted] - [RefundRecoveryDeducted]"
                                              + " AND [CashCommissionDeducted] >= 0 AND [RefundRecoveryDeducted] >= 0");
            // Only a held line may lack an accepted account; a paid line has its transfer reference.
            t.HasCheck("Account", "[PayoutAccountId] IS NOT NULL OR [Status] = 'Held'");
            t.HasCheck("Paid", "[Status] <> 'Paid' OR ([TransferRef] IS NOT NULL AND [PaidAt] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Payouts_PublicId");
        builder.Property(x => x.GrossPayable).HasPrecision(18, 2);
        builder.Property(x => x.CashCommissionDeducted).HasPrecision(18, 2);
        builder.Property(x => x.RefundRecoveryDeducted).HasPrecision(18, 2);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.TransferRef).IsCode(100);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<PayoutRun>().WithMany().HasForeignKey(x => x.PayoutRunId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<PayoutAccount>().WithMany().HasForeignKey(x => x.PayoutAccountId);
        builder.HasIndex(x => new { x.PayoutRunId, x.ProviderId }).IsUnique().HasDatabaseName("UX_Payouts_Run_Provider");
        builder.HasIndex(x => x.ProviderId).HasDatabaseName("IX_Payouts_ProviderId");
    }
}

internal sealed class CashCommissionSettlementConfiguration : IEntityTypeConfiguration<CashCommissionSettlement>
{
    public void Configure(EntityTypeBuilder<CashCommissionSettlement> builder)
    {
        builder.ToTable("CashCommissionSettlements", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<SettlementMethod>(nameof(CashCommissionSettlement.Method));
            t.HasCheck(nameof(CashCommissionSettlement.Amount), "[Amount] > 0");
            // Taken from a payout ⇔ linked to it.
            t.HasCheck("Payout", "([Method] = 'DeductedFromPayout' AND [PayoutId] IS NOT NULL)"
                                 + " OR ([Method] <> 'DeductedFromPayout' AND [PayoutId] IS NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_CashCommissionSettlements_PublicId");
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Method).IsEnumText();
        builder.Property(x => x.Reference).IsCode(100);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Payout>().WithMany().HasForeignKey(x => x.PayoutId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId);
        builder.HasIndex(x => x.ProviderId).HasDatabaseName("IX_CashCommissionSettlements_ProviderId");
    }
}

internal sealed class ReconciliationExceptionConfiguration : IEntityTypeConfiguration<ReconciliationException>
{
    public void Configure(EntityTypeBuilder<ReconciliationException> builder)
    {
        builder.ToTable("ReconciliationExceptions", PaymentTables.Schema, t =>
        {
            t.HasEnumCheck<PaymentGateway>(nameof(ReconciliationException.Gateway), nullable: true);
            t.HasEnumCheck<ReconciliationExceptionType>(nameof(ReconciliationException.ExceptionType));
            t.HasEnumCheck<ReconciliationStatus>(nameof(ReconciliationException.Status));
            t.HasCheck("Resolved", "[Status] = 'Open' OR [ResolvedByUserId] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ReconciliationExceptions_PublicId");
        builder.Property(x => x.Gateway).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        builder.Property(x => x.GatewayReference).IsCode(100);
        builder.Property(x => x.ExceptionType).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.PlatformAmount).HasPrecision(18, 2);
        builder.Property(x => x.GatewayAmount).HasPrecision(18, 2);
        builder.Property(x => x.ResolutionNote).HasMaxLength(500);
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedByUserId);
        builder.HasIndex(x => new { x.Status, x.RunDate }).HasDatabaseName("IX_ReconciliationExceptions_Status_RunDate");
    }
}

internal sealed class PayoutAccountConfiguration : IEntityTypeConfiguration<PayoutAccount>
{
    public void Configure(EntityTypeBuilder<PayoutAccount> builder)
    {
        builder.ToTable("PayoutAccounts", Providers.ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<PayoutMethod>(nameof(PayoutAccount.Method));
            t.HasEnumCheck<PayoutAccountStatus>(nameof(PayoutAccount.Status));
            t.HasCheck(nameof(PayoutAccount.AccountNumberLast4), "LEN([AccountNumberLast4]) = 4");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_PayoutAccounts_PublicId");
        builder.Property(x => x.Method).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.AccountHolderName).HasMaxLength(150);
        builder.Property(x => x.BankOrWalletName).HasMaxLength(100);
        builder.Property(x => x.BranchName).HasMaxLength(100);
        builder.Property(x => x.AccountNumberEncrypted).HasMaxLength(256);
        builder.Property(x => x.AccountNumberLast4).HasMaxLength(4).IsUnicode(false).IsFixedLength();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);

        // One account in use per provider (FR-PAY-020).
        builder.HasIndex(x => x.ProviderId).IsUnique().HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_PayoutAccounts_ProviderId_Active");
    }
}

