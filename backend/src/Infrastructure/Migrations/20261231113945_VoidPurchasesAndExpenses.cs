using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VoidPurchasesAndExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_purchase_payments_amount",
                table: "purchase_payments");

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "purchases",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Completed");

            migrationBuilder.AddColumn<string>(
                name: "void_reason",
                table: "purchases",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "voided_at",
                table: "purchases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "voided_by_id",
                table: "purchases",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "purchase_payments",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateOnly>(
                name: "shop_date",
                table: "purchase_payments",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "expenses",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Completed");

            migrationBuilder.AddColumn<string>(
                name: "void_reason",
                table: "expenses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "void_shop_date",
                table: "expenses",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "voided_at",
                table: "expenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "voided_by_id",
                table: "expenses",
                type: "integer",
                nullable: true);

            // Старые записи: оплата прошла в день самого прихода, иначе касса прошлых дней изменилась бы
            migrationBuilder.Sql("""
                UPDATE purchase_payments pp SET shop_date = p.shop_date, created_at = p.created_at
                FROM purchases p WHERE p.id = pp.purchase_id;
                ALTER TABLE purchase_payments ALTER COLUMN shop_date DROP DEFAULT, ALTER COLUMN created_at DROP DEFAULT;
                ALTER TABLE purchases ALTER COLUMN status DROP DEFAULT;
                ALTER TABLE expenses ALTER COLUMN status DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_purchases_voided_by_id",
                table: "purchases",
                column: "voided_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_purchase_payments_shop_date_payment_account_id",
                table: "purchase_payments",
                columns: new[] { "shop_date", "payment_account_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_purchase_payments_amount",
                table: "purchase_payments",
                sql: "amount <> 0");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_void_shop_date",
                table: "expenses",
                column: "void_shop_date");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_voided_by_id",
                table: "expenses",
                column: "voided_by_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_expenses_void",
                table: "expenses",
                sql: "(status = 'Voided') = (void_shop_date IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_expenses_users_voided_by_id",
                table: "expenses",
                column: "voided_by_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_purchases_users_voided_by_id",
                table: "purchases",
                column: "voided_by_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_expenses_users_voided_by_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_purchases_users_voided_by_id",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "ix_purchases_voided_by_id",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "ix_purchase_payments_shop_date_payment_account_id",
                table: "purchase_payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_purchase_payments_amount",
                table: "purchase_payments");

            migrationBuilder.DropIndex(
                name: "ix_expenses_void_shop_date",
                table: "expenses");

            migrationBuilder.DropIndex(
                name: "ix_expenses_voided_by_id",
                table: "expenses");

            migrationBuilder.DropCheckConstraint(
                name: "ck_expenses_void",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "status",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "void_reason",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "voided_at",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "voided_by_id",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "purchase_payments");

            migrationBuilder.DropColumn(
                name: "shop_date",
                table: "purchase_payments");

            migrationBuilder.DropColumn(
                name: "status",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "void_reason",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "void_shop_date",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "voided_at",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "voided_by_id",
                table: "expenses");

            migrationBuilder.AddCheckConstraint(
                name: "ck_purchase_payments_amount",
                table: "purchase_payments",
                sql: "amount > 0");
        }
    }
}
