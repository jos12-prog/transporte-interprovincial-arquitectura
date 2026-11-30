using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MercadoPagoProviderIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_payments_charge_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.RenameColumn(
                name: "charge_id",
                schema: "sales_payments",
                table: "payments",
                newName: "provider_payment_id");

            migrationBuilder.AddColumn<string>(
                name: "provider_order_id",
                schema: "sales_payments",
                table: "payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_payments_provider_order_id",
                schema: "sales_payments",
                table: "payments",
                column: "provider_order_id",
                unique: true,
                filter: "provider_order_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_payments_provider_payment_id",
                schema: "sales_payments",
                table: "payments",
                column: "provider_payment_id",
                unique: true,
                filter: "provider_payment_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_payments_provider_order_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "UX_payments_provider_payment_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "provider_order_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.RenameColumn(
                name: "provider_payment_id",
                schema: "sales_payments",
                table: "payments",
                newName: "charge_id");

            migrationBuilder.CreateIndex(
                name: "UX_payments_charge_id",
                schema: "sales_payments",
                table: "payments",
                column: "charge_id",
                unique: true,
                filter: "charge_id IS NOT NULL");
        }
    }
}
