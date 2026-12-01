using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Providers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "prv");

            migrationBuilder.CreateTable(
                name: "Providers",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    OwnerUserId = table.Column<long>(type: "bigint", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    IsOnDuty = table.Column<bool>(type: "bit", nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReapplyAllowedAfterUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RatingAverage = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    RatingCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CompletedJobCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ProfilePhotoFileId = table.Column<long>(type: "bigint", nullable: true),
                    BioEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BioNe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MemberSince = table.Column<DateOnly>(type: "date", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Providers", x => x.Id);
                    table.CheckConstraint("CK_Providers_Status", "[Status] IN ('Draft', 'Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected', 'Suspended')");
                    table.CheckConstraint("CK_Providers_Type", "[Type] IN ('Individual', 'Company')");
                    table.ForeignKey(
                        name: "FK_Providers_Files_ProfilePhotoFileId",
                        column: x => x.ProfilePhotoFileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Providers_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkerProfiles",
                schema: "prv",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    LegalFullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                    Gender = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    AddressText = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    HomeWardId = table.Column<int>(type: "int", nullable: true),
                    EmergencyContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    EmergencyContactPhone = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    EmergencyContactRelation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ExperienceYears = table.Column<byte>(type: "tinyint", nullable: true),
                    IdVerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IdDocumentChangedPendingReview = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_WorkerProfiles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkerProfiles_Wards_HomeWardId",
                        column: x => x.HomeWardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AvailabilityRules",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    MemberUserId = table.Column<long>(type: "bigint", nullable: true),
                    DayOfWeek = table.Column<byte>(type: "tinyint", nullable: false),
                    StartLocalTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    EndLocalTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityRules", x => x.Id);
                    table.CheckConstraint("CK_AvailabilityRules_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_AvailabilityRules_StartBeforeEnd", "[StartLocalTime] < [EndLocalTime]");
                    table.ForeignKey(
                        name: "FK_AvailabilityRules_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AvailabilityRules_Users_MemberUserId",
                        column: x => x.MemberUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyMembers",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyProviderId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    MemberRole = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    JoinedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DeactivatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DeactivatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    IsOnDuty = table.Column<bool>(type: "bit", nullable: false),
                    CanBeAssigned = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyMembers", x => x.Id);
                    table.CheckConstraint("CK_CompanyMembers_MemberRole", "[MemberRole] IN ('CompanyAdmin', 'Member')");
                    table.CheckConstraint("CK_CompanyMembers_Status", "[Status] IN ('Active', 'Deactivated')");
                    table.ForeignKey(
                        name: "FK_CompanyMembers_Providers_CompanyProviderId",
                        column: x => x.CompanyProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyMembers_Users_DeactivatedByUserId",
                        column: x => x.DeactivatedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyMembers_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyProfiles",
                schema: "prv",
                columns: table => new
                {
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    LegalName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TradeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RegistrationNo = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    PanVatNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    OfficeAddressText = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OfficeWardId = table.Column<int>(type: "int", nullable: true),
                    ContactPhone = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    RepresentativeUserId = table.Column<long>(type: "bigint", nullable: false),
                    RepresentativeTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyProfiles", x => x.ProviderId);
                    table.ForeignKey(
                        name: "FK_CompanyProfiles_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyProfiles_Users_RepresentativeUserId",
                        column: x => x.RepresentativeUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyProfiles_Wards_OfficeWardId",
                        column: x => x.OfficeWardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderApplications",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ApplicantUserId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: true),
                    CompanyProviderId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CurrentStep = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReviewStartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReviewedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DecisionReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PreviousApplicationId = table.Column<long>(type: "bigint", nullable: true),
                    DraftJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderApplications", x => x.Id);
                    table.CheckConstraint("CK_ProviderApplications_DecisionNote", "[Status] NOT IN ('Rejected', 'ChangesRequested') OR [DecisionNote] IS NOT NULL");
                    table.CheckConstraint("CK_ProviderApplications_DraftJson", "[DraftJson] IS NULL OR ISJSON([DraftJson]) = 1");
                    table.CheckConstraint("CK_ProviderApplications_Status", "[Status] IN ('Draft', 'Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected')");
                    table.CheckConstraint("CK_ProviderApplications_Type", "[Type] IN ('Individual', 'Company', 'Member', 'IdChange')");
                    table.ForeignKey(
                        name: "FK_ProviderApplications_ProviderApplications_PreviousApplicationId",
                        column: x => x.PreviousApplicationId,
                        principalSchema: "prv",
                        principalTable: "ProviderApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderApplications_Providers_CompanyProviderId",
                        column: x => x.CompanyProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderApplications_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderApplications_Users_ApplicantUserId",
                        column: x => x.ApplicantUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderApplications_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderBadges",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Badge = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    GrantedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EvidenceNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RevokedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderBadges", x => x.Id);
                    table.CheckConstraint("CK_ProviderBadges_Badge", "[Badge] IN ('PhoneVerified', 'IdVerified', 'BusinessVerified', 'SkillChecked')");
                    table.CheckConstraint("CK_ProviderBadges_CategoryId", "[Badge] <> 'SkillChecked' OR [CategoryId] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ProviderBadges_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderBadges_ServiceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "cat",
                        principalTable: "ServiceCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderServiceAreas",
                schema: "prv",
                columns: table => new
                {
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    WardId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderServiceAreas", x => new { x.ProviderId, x.WardId });
                    table.ForeignKey(
                        name: "FK_ProviderServiceAreas_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderServiceAreas_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderServices",
                schema: "prv",
                columns: table => new
                {
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RateStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_ProviderServices", x => new { x.ProviderId, x.ServiceId });
                    table.CheckConstraint("CK_ProviderServices_RateStatus", "[RateStatus] IN ('Active', 'OutOfRange')");
                    table.ForeignKey(
                        name: "FK_ProviderServices_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderServices_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "cat",
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ProviderServicesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "prv")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.CreateTable(
                name: "ApplicationChecks",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicationId = table.Column<long>(type: "bigint", nullable: false),
                    CheckCode = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    CheckedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CheckedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationChecks_ProviderApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "prv",
                        principalTable: "ProviderApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApplicationChecks_Users_CheckedByUserId",
                        column: x => x.CheckedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KycDocuments",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicationId = table.Column<long>(type: "bigint", nullable: false),
                    OwnerUserId = table.Column<long>(type: "bigint", nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FileId = table.Column<long>(type: "bigint", nullable: false),
                    ReviewStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IssueDistrictId = table.Column<short>(type: "smallint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KycDocuments", x => x.Id);
                    table.CheckConstraint("CK_KycDocuments_DocumentType", "[DocumentType] IN ('CitizenshipFront', 'CitizenshipBack', 'NationalIdFront', 'NationalIdBack', 'Selfie', 'CompanyRegistration', 'PanVatCertificate', 'AuthorityLetter', 'SkillCertificate', 'PastWorkPhoto')");
                    table.CheckConstraint("CK_KycDocuments_ReviewStatus", "[ReviewStatus] IN ('Pending', 'Accepted', 'Rejected')");
                    table.ForeignKey(
                        name: "FK_KycDocuments_Districts_IssueDistrictId",
                        column: x => x.IssueDistrictId,
                        principalSchema: "geo",
                        principalTable: "Districts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KycDocuments_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KycDocuments_ProviderApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "prv",
                        principalTable: "ProviderApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KycDocuments_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationChecks_ApplicationId",
                schema: "prv",
                table: "ApplicationChecks",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationChecks_CheckedByUserId",
                schema: "prv",
                table: "ApplicationChecks",
                column: "CheckedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityRules_MemberUserId",
                schema: "prv",
                table: "AvailabilityRules",
                column: "MemberUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityRules_ProviderId_DayOfWeek",
                schema: "prv",
                table: "AvailabilityRules",
                columns: new[] { "ProviderId", "DayOfWeek" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyMembers_CompanyProviderId",
                schema: "prv",
                table: "CompanyMembers",
                column: "CompanyProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyMembers_DeactivatedByUserId",
                schema: "prv",
                table: "CompanyMembers",
                column: "DeactivatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CompanyMembers_PublicId",
                schema: "prv",
                table: "CompanyMembers",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CompanyMembers_UserId_Active",
                schema: "prv",
                table: "CompanyMembers",
                column: "UserId",
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyProfiles_OfficeWardId",
                schema: "prv",
                table: "CompanyProfiles",
                column: "OfficeWardId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyProfiles_RepresentativeUserId",
                schema: "prv",
                table: "CompanyProfiles",
                column: "RepresentativeUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CompanyProfiles_PanVatNo",
                schema: "prv",
                table: "CompanyProfiles",
                column: "PanVatNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CompanyProfiles_RegistrationNo",
                schema: "prv",
                table: "CompanyProfiles",
                column: "RegistrationNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_ApplicationId",
                schema: "prv",
                table: "KycDocuments",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_FileId",
                schema: "prv",
                table: "KycDocuments",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_IssueDistrictId",
                schema: "prv",
                table: "KycDocuments",
                column: "IssueDistrictId");

            migrationBuilder.CreateIndex(
                name: "IX_KycDocuments_OwnerUserId",
                schema: "prv",
                table: "KycDocuments",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_ApplicantUserId_Type",
                schema: "prv",
                table: "ProviderApplications",
                columns: new[] { "ApplicantUserId", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_CompanyProviderId",
                schema: "prv",
                table: "ProviderApplications",
                column: "CompanyProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_PreviousApplicationId",
                schema: "prv",
                table: "ProviderApplications",
                column: "PreviousApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_ProviderId",
                schema: "prv",
                table: "ProviderApplications",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_ReviewedByUserId",
                schema: "prv",
                table: "ProviderApplications",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_Status_SubmittedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                columns: new[] { "Status", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_ProviderApplications_PublicId",
                schema: "prv",
                table: "ProviderApplications",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderBadges_CategoryId",
                schema: "prv",
                table: "ProviderBadges",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "UX_ProviderBadges_Current",
                schema: "prv",
                table: "ProviderBadges",
                columns: new[] { "ProviderId", "Badge", "CategoryId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_ProviderBadges_PublicId",
                schema: "prv",
                table: "ProviderBadges",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Providers_ProfilePhotoFileId",
                schema: "prv",
                table: "Providers",
                column: "ProfilePhotoFileId");

            migrationBuilder.CreateIndex(
                name: "IX_Providers_Status_Type",
                schema: "prv",
                table: "Providers",
                columns: new[] { "Status", "Type" })
                .Annotation("SqlServer:Include", new[] { "RatingAverage", "RatingCount", "CompletedJobCount" });

            migrationBuilder.CreateIndex(
                name: "UX_Providers_OwnerUserId_Individual",
                schema: "prv",
                table: "Providers",
                column: "OwnerUserId",
                unique: true,
                filter: "[Type] = 'Individual'");

            migrationBuilder.CreateIndex(
                name: "UX_Providers_PublicId",
                schema: "prv",
                table: "Providers",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderServiceAreas_WardId",
                schema: "prv",
                table: "ProviderServiceAreas",
                column: "WardId")
                .Annotation("SqlServer:Include", new[] { "ProviderId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderServices_ServiceId",
                schema: "prv",
                table: "ProviderServices",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkerProfiles_HomeWardId",
                schema: "prv",
                table: "WorkerProfiles",
                column: "HomeWardId");

            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [prv].[TR_ApplicationChecks_AppendOnly] ON [prv].[ApplicationChecks] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''prv.ApplicationChecks is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([ApplicationId]) OR UPDATE([CheckCode]) OR UPDATE([Passed]) OR UPDATE([CheckedByUserId]) OR UPDATE([CheckedAtUtc]) OR UPDATE([Note]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''prv.ApplicationChecks is append-only: rows cannot be changed.'', 1;
END')");

            // A company profile may only belong to a provider of type Company (SCHEMA_TABLES §5).
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [prv].[TR_CompanyProfiles_CompanyOnly] ON [prv].[CompanyProfiles] AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN [prv].[Providers] p ON p.[Id] = i.[ProviderId] WHERE p.[Type] <> ''Company'')
        THROW 51002, ''prv.CompanyProfiles: the provider must be a company.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [prv].[TR_CompanyProfiles_CompanyOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [prv].[TR_ApplicationChecks_AppendOnly];");

            migrationBuilder.DropTable(
                name: "ApplicationChecks",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "AvailabilityRules",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "CompanyMembers",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "CompanyProfiles",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "KycDocuments",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "ProviderBadges",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "ProviderServiceAreas",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "ProviderServices",
                schema: "prv")
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "ProviderServicesHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "prv")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.DropTable(
                name: "WorkerProfiles",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "ProviderApplications",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "Providers",
                schema: "prv");
        }
    }
}
