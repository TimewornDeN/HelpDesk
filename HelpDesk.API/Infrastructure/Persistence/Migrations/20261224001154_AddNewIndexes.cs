using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelpDesk.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNewIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TicketStatusChanges_TicketId_ChangedAt",
                table: "TicketStatusChanges");

            migrationBuilder.DropIndex(
                name: "IX_Comments_TicketId_CreatedAt",
                table: "Comments");

            migrationBuilder.CreateIndex(
                name: "IX_TicketStatusChanges_TicketId_ChangedAt_Id",
                table: "TicketStatusChanges",
                columns: new[] { "TicketId", "ChangedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Comments_TicketId_CreatedAt_Id",
                table: "Comments",
                columns: new[] { "TicketId", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TicketStatusChanges_TicketId_ChangedAt_Id",
                table: "TicketStatusChanges");

            migrationBuilder.DropIndex(
                name: "IX_Comments_TicketId_CreatedAt_Id",
                table: "Comments");

            migrationBuilder.CreateIndex(
                name: "IX_TicketStatusChanges_TicketId_ChangedAt",
                table: "TicketStatusChanges",
                columns: new[] { "TicketId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Comments_TicketId_CreatedAt",
                table: "Comments",
                columns: new[] { "TicketId", "CreatedAt" });
        }
    }
}
