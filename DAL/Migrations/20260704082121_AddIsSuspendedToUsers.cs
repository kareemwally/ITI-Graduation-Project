using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddIsSuspendedToUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOffers_AspNetUsers_BuyerId1",
                table: "PurchaseOffers");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOffers_BuyerId1",
                table: "PurchaseOffers");

            migrationBuilder.DropColumn(
                name: "BuyerId1",
                table: "PurchaseOffers");

            migrationBuilder.AlterColumn<int>(
                name: "BuyerId",
                table: "PurchaseOffers",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<bool>(
                name: "IsSuspended",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOffers_BuyerId",
                table: "PurchaseOffers",
                column: "BuyerId");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOffers_AspNetUsers_BuyerId",
                table: "PurchaseOffers",
                column: "BuyerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOffers_AspNetUsers_BuyerId",
                table: "PurchaseOffers");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOffers_BuyerId",
                table: "PurchaseOffers");

            migrationBuilder.DropColumn(
                name: "IsSuspended",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "BuyerId",
                table: "PurchaseOffers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "BuyerId1",
                table: "PurchaseOffers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOffers_BuyerId1",
                table: "PurchaseOffers",
                column: "BuyerId1");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOffers_AspNetUsers_BuyerId1",
                table: "PurchaseOffers",
                column: "BuyerId1",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
