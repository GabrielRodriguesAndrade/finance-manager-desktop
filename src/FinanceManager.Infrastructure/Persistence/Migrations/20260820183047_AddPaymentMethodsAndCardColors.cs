using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentMethodsAndCardColors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreditCardId",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "expenses",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Cash");

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "credit_cards",
                type: "character varying(7)",
                maxLength: 7,
                nullable: false,
                defaultValue: "#0F766E");

            migrationBuilder.CreateIndex(
                name: "IX_expenses_CreditCardId_UserId",
                table: "expenses",
                columns: new[] { "CreditCardId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_expenses_UserId_CreditCardId",
                table: "expenses",
                columns: new[] { "UserId", "CreditCardId" });

            migrationBuilder.AddForeignKey(
                name: "FK_expenses_credit_cards_CreditCardId_UserId",
                table: "expenses",
                columns: new[] { "CreditCardId", "UserId" },
                principalTable: "credit_cards",
                principalColumns: new[] { "Id", "UserId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_expenses_credit_cards_CreditCardId_UserId",
                table: "expenses");

            migrationBuilder.DropIndex(
                name: "IX_expenses_CreditCardId_UserId",
                table: "expenses");

            migrationBuilder.DropIndex(
                name: "IX_expenses_UserId_CreditCardId",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "CreditCardId",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "credit_cards");
        }
    }
}
