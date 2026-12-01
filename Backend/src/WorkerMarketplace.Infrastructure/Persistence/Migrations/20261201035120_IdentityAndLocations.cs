using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IdentityAndLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "idn");

            migrationBuilder.EnsureSchema(
                name: "geo");

            migrationBuilder.CreateTable(
                name: "Permissions",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<short>(type: "smallint", nullable: false),
                    Code = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Provinces",
                schema: "geo",
                columns: table => new
                {
                    Id = table.Column<short>(type: "smallint", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameNe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Provinces", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<short>(type: "smallint", nullable: false),
                    Code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: true),
                    PhoneVerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    PreferredLanguage = table.Column<string>(type: "char(2)", nullable: false, defaultValue: "en"),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    IsStaff = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                    FailedLoginCount = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    LockedUntilUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastLoginAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DeletionRequestedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AnonymisedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.CheckConstraint("CK_Users_Email", "[IsStaff] = 0 OR [Email] IS NOT NULL");
                    table.CheckConstraint("CK_Users_PasswordHash", "[IsStaff] = 1 OR [PasswordHash] IS NULL");
                    table.CheckConstraint("CK_Users_PreferredLanguage", "[PreferredLanguage] IN ('en', 'ne')");
                    table.CheckConstraint("CK_Users_Status", "[Status] IN ('PendingProfile', 'Active', 'Restricted', 'Suspended', 'Deactivated', 'Anonymised')");
                });

            migrationBuilder.CreateTable(
                name: "Districts",
                schema: "geo",
                columns: table => new
                {
                    Id = table.Column<short>(type: "smallint", nullable: false),
                    ProvinceId = table.Column<short>(type: "smallint", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameNe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Districts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Districts_Provinces_ProvinceId",
                        column: x => x.ProvinceId,
                        principalSchema: "geo",
                        principalTable: "Provinces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                schema: "idn",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    MarketingOptIn = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPreferences", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_NotificationPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OtpRequests",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhoneNumber = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: true),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CodeHash = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    AttemptCount = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    MaxAttempts = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)5),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    InvalidatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RequestIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    DeviceId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OtpRequests", x => x.Id);
                    table.CheckConstraint("CK_OtpRequests_Purpose", "[Purpose] IN ('Login', 'PhoneChangeOld', 'PhoneChangeNew', 'AccountDeletion', 'StaffLogin')");
                    table.ForeignKey(
                        name: "FK_OtpRequests_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffPasswordLinks",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    TokenHash = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UsedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IssuedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffPasswordLinks", x => x.Id);
                    table.CheckConstraint("CK_StaffPasswordLinks_Purpose", "[Purpose] IN ('SetUp', 'Reset')");
                    table.ForeignKey(
                        name: "FK_StaffPasswordLinks_Users_IssuedByUserId",
                        column: x => x.IssuedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffPasswordLinks_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffPermissions",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    PermissionId = table.Column<short>(type: "smallint", nullable: false),
                    GrantedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffPermissions", x => x.Id);
                    table.CheckConstraint("CK_StaffPermissions_GrantedByUserId", "[GrantedByUserId] <> [UserId]");
                    table.ForeignKey(
                        name: "FK_StaffPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "idn",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffPermissions_Users_GrantedByUserId",
                        column: x => x.GrantedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TermsAcceptances",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DocumentVersion = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    AgeConfirmed18 = table.Column<bool>(type: "bit", nullable: false),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    IpAddress = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TermsAcceptances", x => x.Id);
                    table.CheckConstraint("CK_TermsAcceptances_DocumentType", "[DocumentType] IN ('Terms', 'Privacy', 'ProviderAgreement')");
                    table.ForeignKey(
                        name: "FK_TermsAcceptances_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserRoles",
                schema: "idn",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    RoleId = table.Column<short>(type: "smallint", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "idn",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSessions",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    ActiveRoleId = table.Column<short>(type: "smallint", nullable: false),
                    App = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DeviceName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Platform = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RevokedReason = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSessions", x => x.Id);
                    table.CheckConstraint("CK_UserSessions_App", "[App] IN ('CustomerApp', 'ProviderApp', 'CustomerWeb', 'ProviderWeb', 'AdminWeb')");
                    table.ForeignKey(
                        name: "FK_UserSessions_Roles_ActiveRoleId",
                        column: x => x.ActiveRoleId,
                        principalSchema: "idn",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserSessions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Municipalities",
                schema: "geo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    DistrictId = table.Column<short>(type: "smallint", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameNe = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Municipalities", x => x.Id);
                    table.CheckConstraint("CK_Municipalities_Type", "[Type] IN ('Metropolitan', 'SubMetropolitan', 'Municipality', 'RuralMunicipality')");
                    table.ForeignKey(
                        name: "FK_Municipalities_Districts_DistrictId",
                        column: x => x.DistrictId,
                        principalSchema: "geo",
                        principalTable: "Districts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeviceTokens",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<long>(type: "bigint", nullable: true),
                    App = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Platform = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Token = table.Column<string>(type: "varchar(512)", unicode: false, maxLength: 512, nullable: false),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DisabledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceTokens", x => x.Id);
                    table.CheckConstraint("CK_DeviceTokens_App", "[App] IN ('CustomerApp', 'ProviderApp', 'CustomerWeb', 'ProviderWeb', 'AdminWeb')");
                    table.CheckConstraint("CK_DeviceTokens_Platform", "[Platform] IN ('android', 'ios', 'web')");
                    table.ForeignKey(
                        name: "FK_DeviceTokens_UserSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "idn",
                        principalTable: "UserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeviceTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                schema: "idn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UsedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReplacedByTokenId = table.Column<long>(type: "bigint", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_RefreshTokens_ReplacedByTokenId",
                        column: x => x.ReplacedByTokenId,
                        principalSchema: "idn",
                        principalTable: "RefreshTokens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_UserSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "idn",
                        principalTable: "UserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Wards",
                schema: "geo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MunicipalityId = table.Column<int>(type: "int", nullable: false),
                    WardNo = table.Column<byte>(type: "tinyint", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_Wards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Wards_Municipalities_MunicipalityId",
                        column: x => x.MunicipalityId,
                        principalSchema: "geo",
                        principalTable: "Municipalities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "WardsHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "geo")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.InsertData(
                schema: "idn",
                table: "Permissions",
                columns: new[] { "Id", "Code", "CreatedAtUtc", "CreatedByUserId", "Description", "UpdatedAtUtc", "UpdatedByUserId" },
                values: new object[,]
                {
                    { (short)1, "dashboard.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View the admin dashboard", null, null },
                    { (short)2, "kyc.review", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Review provider applications and identity documents", null, null },
                    { (short)3, "catalog.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Manage categories and services", null, null },
                    { (short)4, "pricing.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Manage price ranges and commission rules", null, null },
                    { (short)5, "users.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View user accounts", null, null },
                    { (short)6, "users.restrict", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Restrict, suspend or reactivate user accounts", null, null },
                    { (short)7, "bookings.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View all bookings", null, null },
                    { (short)8, "bookings.cancel", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Cancel bookings on behalf of users", null, null },
                    { (short)9, "bookings.complete-manual", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Complete a booking manually", null, null },
                    { (short)10, "disputes.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View disputes", null, null },
                    { (short)11, "disputes.resolve", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Resolve disputes", null, null },
                    { (short)12, "refunds.approve", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Approve refunds", null, null },
                    { (short)13, "payments.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View payments", null, null },
                    { (short)14, "payments.reconcile", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Reconcile payments with the payment provider", null, null },
                    { (short)15, "payouts.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Manage provider payouts", null, null },
                    { (short)16, "fraud.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Manage fraud flags", null, null },
                    { (short)17, "reviews.moderate", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Moderate reviews", null, null },
                    { (short)18, "reports.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View reports", null, null },
                    { (short)19, "audit.view", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View the audit log", null, null },
                    { (short)20, "settings.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Change system settings", null, null },
                    { (short)21, "staff.manage", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Manage staff accounts and their permissions", null, null },
                    { (short)22, "cases.assign", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Assign support cases to agents", null, null },
                    { (short)23, "cases.assigned", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Work on support cases assigned to them", null, null },
                    { (short)24, "bookings.view-limited", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "View limited booking details for an assigned case", null, null },
                    { (short)25, "chat.read-for-assigned-case", new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Read the booking chat for an assigned case", null, null }
                });

            migrationBuilder.InsertData(
                schema: "idn",
                table: "Roles",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { (short)1, "Customer", "Customer" },
                    { (short)2, "IndividualWorker", "Individual worker" },
                    { (short)3, "CompanyAdmin", "Company admin" },
                    { (short)4, "CompanyMember", "Company team member" },
                    { (short)5, "Admin", "Admin" },
                    { (short)6, "SupportAgent", "Support agent" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_SessionId",
                schema: "idn",
                table: "DeviceTokens",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_UserId",
                schema: "idn",
                table: "DeviceTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_DeviceTokens_Token",
                schema: "idn",
                table: "DeviceTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Districts_ProvinceId",
                schema: "geo",
                table: "Districts",
                column: "ProvinceId");

            migrationBuilder.CreateIndex(
                name: "IX_Municipalities_DistrictId",
                schema: "geo",
                table: "Municipalities",
                column: "DistrictId");

            migrationBuilder.CreateIndex(
                name: "IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                columns: new[] { "PhoneNumber", "Purpose", "CreatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_OtpRequests_UserId",
                schema: "idn",
                table: "OtpRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_Permissions_Code",
                schema: "idn",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_FamilyId",
                schema: "idn",
                table: "RefreshTokens",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ReplacedByTokenId",
                schema: "idn",
                table: "RefreshTokens",
                column: "ReplacedByTokenId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_SessionId",
                schema: "idn",
                table: "RefreshTokens",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "idn",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_RefreshTokens_TokenHash",
                schema: "idn",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Roles_Code",
                schema: "idn",
                table: "Roles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffPasswordLinks_IssuedByUserId",
                schema: "idn",
                table: "StaffPasswordLinks",
                column: "IssuedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffPasswordLinks_UserId",
                schema: "idn",
                table: "StaffPasswordLinks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_StaffPasswordLinks_TokenHash",
                schema: "idn",
                table: "StaffPasswordLinks",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffPermissions_GrantedByUserId",
                schema: "idn",
                table: "StaffPermissions",
                column: "GrantedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffPermissions_PermissionId",
                schema: "idn",
                table: "StaffPermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "UX_StaffPermissions_UserId_PermissionId_Active",
                schema: "idn",
                table: "StaffPermissions",
                columns: new[] { "UserId", "PermissionId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TermsAcceptances_UserId",
                schema: "idn",
                table: "TermsAcceptances",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                schema: "idn",
                table: "UserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Status",
                schema: "idn",
                table: "Users",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "UX_Users_Email",
                schema: "idn",
                table: "Users",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Users_PhoneNumber_NonStaff",
                schema: "idn",
                table: "Users",
                column: "PhoneNumber",
                unique: true,
                filter: "[PhoneNumber] IS NOT NULL AND [IsStaff] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_Users_PhoneNumber_Staff",
                schema: "idn",
                table: "Users",
                column: "PhoneNumber",
                unique: true,
                filter: "[PhoneNumber] IS NOT NULL AND [IsStaff] = 1");

            migrationBuilder.CreateIndex(
                name: "UX_Users_PublicId",
                schema: "idn",
                table: "Users",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_ActiveRoleId",
                schema: "idn",
                table: "UserSessions",
                column: "ActiveRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_UserId_RevokedAtUtc",
                schema: "idn",
                table: "UserSessions",
                columns: new[] { "UserId", "RevokedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_UserSessions_PublicId",
                schema: "idn",
                table: "UserSessions",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Wards_MunicipalityId_WardNo",
                schema: "geo",
                table: "Wards",
                columns: new[] { "MunicipalityId", "WardNo" },
                unique: true);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_StaffPermissions_AppendOnly] ON [idn].[StaffPermissions] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.StaffPermissions is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([PermissionId]) OR UPDATE([GrantedByUserId]) OR UPDATE([GrantedAtUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.StaffPermissions is append-only: only RevokedByUserId, RevokedAtUtc can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_OtpRequests_AppendOnly] ON [idn].[OtpRequests] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.OtpRequests is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PhoneNumber]) OR UPDATE([UserId]) OR UPDATE([Purpose]) OR UPDATE([CodeHash]) OR UPDATE([ExpiresAtUtc]) OR UPDATE([MaxAttempts]) OR UPDATE([RequestIp]) OR UPDATE([DeviceId]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.OtpRequests is append-only: only AttemptCount, ConsumedAtUtc, InvalidatedAtUtc can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_RefreshTokens_AppendOnly] ON [idn].[RefreshTokens] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.RefreshTokens is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([SessionId]) OR UPDATE([UserId]) OR UPDATE([TokenHash]) OR UPDATE([FamilyId]) OR UPDATE([ExpiresAtUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.RefreshTokens is append-only: only UsedAtUtc, ReplacedByTokenId, RevokedAtUtc can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([AgeConfirmed18]) OR UPDATE([AcceptedAtUtc]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_StaffPermissions_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_OtpRequests_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_RefreshTokens_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];");

            migrationBuilder.DropTable(
                name: "DeviceTokens",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "NotificationPreferences",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "OtpRequests",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "RefreshTokens",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "StaffPasswordLinks",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "StaffPermissions",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "TermsAcceptances",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "UserRoles",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "Wards",
                schema: "geo")
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "WardsHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "geo")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.DropTable(
                name: "UserSessions",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "Permissions",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "Municipalities",
                schema: "geo");

            migrationBuilder.DropTable(
                name: "Roles",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "idn");

            migrationBuilder.DropTable(
                name: "Districts",
                schema: "geo");

            migrationBuilder.DropTable(
                name: "Provinces",
                schema: "geo");
        }
    }
}
