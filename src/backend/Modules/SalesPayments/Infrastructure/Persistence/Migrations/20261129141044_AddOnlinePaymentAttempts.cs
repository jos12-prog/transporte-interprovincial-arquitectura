using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlinePaymentAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "agent_user_id",
                schema: "sales_payments",
                table: "sales",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "channel",
                schema: "sales_payments",
                table: "sales",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Counter");

            migrationBuilder.AddColumn<Guid>(
                name: "passenger_user_id",
                schema: "sales_payments",
                table: "sales",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "sale_id",
                schema: "sales_payments",
                table: "payments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "approved_at_utc",
                schema: "sales_payments",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<string>(
                name: "charge_id",
                schema: "sales_payments",
                table: "payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "client_request_id",
                schema: "sales_payments",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                schema: "sales_payments",
                table: "payments",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<Guid>(
                name: "passenger_user_id",
                schema: "sales_payments",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "refunded_at_utc",
                schema: "sales_payments",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reservation_id",
                schema: "sales_payments",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "user_message",
                schema: "sales_payments",
                table: "payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_payments_charge_id",
                schema: "sales_payments",
                table: "payments",
                column: "charge_id",
                unique: true,
                filter: "charge_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_payments_passenger_reservation_request",
                schema: "sales_payments",
                table: "payments",
                columns: new[] { "passenger_user_id", "reservation_id", "client_request_id" },
                unique: true,
                filter: "client_request_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_payments_pending_reservation",
                schema: "sales_payments",
                table: "payments",
                column: "reservation_id",
                unique: true,
                filter: "reservation_id IS NOT NULL AND status = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_payments_charge_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "UX_payments_passenger_reservation_request",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "UX_payments_pending_reservation",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "channel",
                schema: "sales_payments",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "passenger_user_id",
                schema: "sales_payments",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "charge_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "passenger_user_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "refunded_at_utc",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "reservation_id",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "user_message",
                schema: "sales_payments",
                table: "payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "agent_user_id",
                schema: "sales_payments",
                table: "sales",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "sale_id",
                schema: "sales_payments",
                table: "payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "approved_at_utc",
                schema: "sales_payments",
                table: "payments",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);
        }
    }
}
