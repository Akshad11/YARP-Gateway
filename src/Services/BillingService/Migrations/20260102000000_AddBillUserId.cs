using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingService.Migrations
{
    [Microsoft.EntityFrameworkCore.Infrastructure.DbContext(typeof(BillingService.Data.BillingDbContext))]
    [Migration("20260102000000_AddBillUserId")]
    public partial class AddBillUserId : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                table: "bills",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserId",
                table: "bills");
        }
    }
}
