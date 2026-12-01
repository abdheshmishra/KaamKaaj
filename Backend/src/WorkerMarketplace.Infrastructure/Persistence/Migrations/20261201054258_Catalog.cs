using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Catalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cat");

            migrationBuilder.EnsureSchema(
                name: "fil");

            migrationBuilder.CreateTable(
                name: "Files",
                schema: "fil",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ContentType = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Sensitivity = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    UploadedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    ScanStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    RetentionUntilUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.Id);
                    table.CheckConstraint("CK_Files_Purpose", "[Purpose] IN ('KycDocument', 'BookingPhoto', 'WorkEvidence', 'ChatPhoto', 'CaseEvidence', 'CategoryIcon', 'ProfilePhoto')");
                    table.CheckConstraint("CK_Files_ScanStatus", "[ScanStatus] IN ('Pending', 'Clean', 'Rejected')");
                    table.CheckConstraint("CK_Files_Sensitivity", "[Sensitivity] IN ('Public', 'Private', 'Restricted')");
                    table.ForeignKey(
                        name: "FK_Files_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceCategories",
                schema: "cat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameNe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DescriptionNe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IconFileId = table.Column<long>(type: "bigint", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodStartColumn", true),
                    ValidToUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceCategories", x => x.Id);
                    table.CheckConstraint("CK_ServiceCategories_NameNe", "[IsActive] = 0 OR [NameNe] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ServiceCategories_Files_IconFileId",
                        column: x => x.IconFileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ServiceCategoriesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "cat")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.CreateTable(
                name: "CommissionRules",
                schema: "cat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    CommissionPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionRules", x => x.Id);
                    table.CheckConstraint("CK_CommissionRules_CommissionPercent", "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");
                    table.ForeignKey(
                        name: "FK_CommissionRules_ServiceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "cat",
                        principalTable: "ServiceCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                schema: "cat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameNe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DescriptionNe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BookingMode = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PriceBasis = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    UnitNameEn = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    UnitNameNe = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    MinHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    VisitFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    InspectionFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    FeeDisclosureEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FeeDisclosureNe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    WhatsIncludedEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    WhatsIncludedNe = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultDurationMinutes = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)120),
                    MaxQuantity = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)20),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodStartColumn", true),
                    ValidToUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                    table.CheckConstraint("CK_Services_ActiveNeedsRange", "[IsActive] = 0 OR [BookingMode] = 'Quotation' OR ([PriceBasis] IS NOT NULL AND [MinPrice] IS NOT NULL AND [MaxPrice] IS NOT NULL)");
                    table.CheckConstraint("CK_Services_BookingMode", "[BookingMode] IN ('FixedPrice', 'Quotation', 'Both')");
                    table.CheckConstraint("CK_Services_NameNe", "[IsActive] = 0 OR [NameNe] IS NOT NULL");
                    table.CheckConstraint("CK_Services_PriceBasis", "[PriceBasis] IS NULL OR [PriceBasis] IN ('Fixed', 'PerUnit', 'PerHour', 'StartingFrom')");
                    table.CheckConstraint("CK_Services_PriceRange", "[MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice]");
                    table.ForeignKey(
                        name: "FK_Services_ServiceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "cat",
                        principalTable: "ServiceCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ServicesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "cat")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.InsertData(
                schema: "cat",
                table: "ServiceCategories",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedByUserId", "DescriptionEn", "DescriptionNe", "IconFileId", "IsActive", "NameEn", "NameNe", "PublicId", "SortOrder", "UpdatedAtUtc", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Plumbing", null, new Guid("01938f00-0a01-7b00-8000-000000000001"), 1, null, null },
                    { 2, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Electrical", null, new Guid("01938f00-0a01-7b00-8000-000000000002"), 2, null, null },
                    { 3, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Carpentry", null, new Guid("01938f00-0a01-7b00-8000-000000000003"), 3, null, null },
                    { 4, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Painting", null, new Guid("01938f00-0a01-7b00-8000-000000000004"), 4, null, null },
                    { 5, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Cleaning", null, new Guid("01938f00-0a01-7b00-8000-000000000005"), 5, null, null },
                    { 6, new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, null, false, "Masonry", null, new Guid("01938f00-0a01-7b00-8000-000000000006"), 6, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "UX_CommissionRules_CategoryId_Current",
                schema: "cat",
                table: "CommissionRules",
                column: "CategoryId",
                unique: true,
                filter: "[EffectiveToUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Files_UploadedByUserId",
                schema: "fil",
                table: "Files",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Files_PublicId",
                schema: "fil",
                table: "Files",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Files_StorageKey",
                schema: "fil",
                table: "Files",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_IconFileId",
                schema: "cat",
                table: "ServiceCategories",
                column: "IconFileId");

            migrationBuilder.CreateIndex(
                name: "UX_ServiceCategories_PublicId",
                schema: "cat",
                table: "ServiceCategories",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Services_CategoryId_IsActive_SortOrder",
                schema: "cat",
                table: "Services",
                columns: new[] { "CategoryId", "IsActive", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_Services_PublicId",
                schema: "cat",
                table: "Services",
                column: "PublicId",
                unique: true);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [cat].[TR_CommissionRules_AppendOnly] ON [cat].[CommissionRules] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''cat.CommissionRules is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([CategoryId]) OR UPDATE([CommissionPercent]) OR UPDATE([EffectiveFromUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''cat.CommissionRules is append-only: only EffectiveToUtc can change.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [cat].[TR_CommissionRules_AppendOnly];");

            migrationBuilder.DropTable(
                name: "CommissionRules",
                schema: "cat");

            migrationBuilder.DropTable(
                name: "Services",
                schema: "cat")
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ServicesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "cat")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.DropTable(
                name: "ServiceCategories",
                schema: "cat")
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ServiceCategoriesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "cat")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.DropTable(
                name: "Files",
                schema: "fil");
        }
    }
}
