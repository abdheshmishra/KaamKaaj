using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppChannel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OutboxMessages_Channel",
                schema: "com",
                table: "OutboxMessages");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutboxMessages_Channel",
                schema: "com",
                table: "OutboxMessages",
                sql: "[Channel] IS NULL OR [Channel] IN ('Push', 'Sms', 'SignalR', 'Email', 'Internal', 'WhatsApp')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OutboxMessages_Channel",
                schema: "com",
                table: "OutboxMessages");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutboxMessages_Channel",
                schema: "com",
                table: "OutboxMessages",
                sql: "[Channel] IS NULL OR [Channel] IN ('Push', 'Sms', 'SignalR', 'Email', 'Internal')");
        }
    }
}
