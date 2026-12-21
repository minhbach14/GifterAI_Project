using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gifter.Mvc.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class FixWelcomeCredits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "OrderItemId",
                table: "UserAiEntitlements",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.CreateIndex(
                name: "IX_UserAiEntitlements_UserId",
                table: "UserAiEntitlements",
                column: "UserId",
                unique: true,
                filter: "[OrderItemId] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserAiEntitlements_UserId",
                table: "UserAiEntitlements");

            migrationBuilder.AlterColumn<int>(
                name: "OrderItemId",
                table: "UserAiEntitlements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);
        }
    }
}
