using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AI_Turtor.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentIdToConversation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DocumentId",
                table: "Conversations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_DocumentId",
                table: "Conversations",
                column: "DocumentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations",
                column: "DocumentId",
                principalTable: "Documents",
                principalColumn: "DocumentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_DocumentId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "DocumentId",
                table: "Conversations");
        }
    }
}
