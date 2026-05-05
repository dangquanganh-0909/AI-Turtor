using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AI_Turtor.Migrations
{
    /// <inheritdoc />
    public partial class AddConversationDocumentCascade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations");

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations",
                column: "DocumentId",
                principalTable: "Documents",
                principalColumn: "DocumentId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations");

            migrationBuilder.AddForeignKey(
                name: "FK_Conversations_Documents_DocumentId",
                table: "Conversations",
                column: "DocumentId",
                principalTable: "Documents",
                principalColumn: "DocumentId");
        }
    }
}
