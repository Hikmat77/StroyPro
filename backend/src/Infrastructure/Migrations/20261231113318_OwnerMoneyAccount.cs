using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OwnerMoneyAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "outgoing_only",
                table: "payment_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_accounts_outgoing",
                table: "payment_accounts",
                sql: "NOT (is_cash AND outgoing_only)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_accounts_outgoing",
                table: "payment_accounts");

            migrationBuilder.DropColumn(
                name: "outgoing_only",
                table: "payment_accounts");
        }
    }
}
