using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClearerColumnNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The append-only trigger on TermsAcceptances names the AgeConfirmed18 column, so it is dropped before the
            // rename and created again (with the new name) at the end of this step.
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AvailabilityRules_StartBeforeEnd",
                schema: "prv",
                table: "AvailabilityRules");

            migrationBuilder.RenameColumn(
                name: "IdDocumentChangedPendingReview",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "IdChangePendingReview");

            migrationBuilder.RenameColumn(
                name: "AgeConfirmed18",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "ConfirmedOver18");

            migrationBuilder.RenameColumn(
                name: "LocalDate",
                schema: "prv",
                table: "DaysOff",
                newName: "OffDate");

            migrationBuilder.RenameIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff",
                newName: "UX_DaysOff_ProviderId_MemberUserId_OffDate");

            migrationBuilder.RenameColumn(
                name: "StartLocalTime",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "StartTime");

            migrationBuilder.RenameColumn(
                name: "EndLocalTime",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "EndTime");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AvailabilityRules_StartBeforeEnd",
                schema: "prv",
                table: "AvailabilityRules",
                sql: "[StartTime] < [EndTime]");

            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([ConfirmedOver18]) OR UPDATE([AcceptedAt]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AvailabilityRules_StartBeforeEnd",
                schema: "prv",
                table: "AvailabilityRules");

            migrationBuilder.RenameColumn(
                name: "IdChangePendingReview",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "IdDocumentChangedPendingReview");

            migrationBuilder.RenameColumn(
                name: "ConfirmedOver18",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "AgeConfirmed18");

            migrationBuilder.RenameColumn(
                name: "OffDate",
                schema: "prv",
                table: "DaysOff",
                newName: "LocalDate");

            migrationBuilder.RenameIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_OffDate",
                schema: "prv",
                table: "DaysOff",
                newName: "UX_DaysOff_ProviderId_MemberUserId_LocalDate");

            migrationBuilder.RenameColumn(
                name: "StartTime",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "StartLocalTime");

            migrationBuilder.RenameColumn(
                name: "EndTime",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "EndLocalTime");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AvailabilityRules_StartBeforeEnd",
                schema: "prv",
                table: "AvailabilityRules",
                sql: "[StartLocalTime] < [EndLocalTime]");
        }
    }
}
