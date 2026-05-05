using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AI_Turtor.Migrations
{
    /// <inheritdoc />
    public partial class FixAdminEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "UserId",
                keyValue: 999,
                column: "Email",
                value: "admin@gmail.com");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "UserId",
                keyValue: 999,
                column: "Email",
                value: "admin@aitutor.com");
        }
    }
}
