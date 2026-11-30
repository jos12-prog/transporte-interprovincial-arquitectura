using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlinePaymentCheckout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contact_email",
                schema: "reservations",
                table: "reservations",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_phone",
                schema: "reservations",
                table: "reservations",
                type: "character varying(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "passenger_user_id",
                schema: "reservations",
                table: "reservations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "whatsapp_consent_at_utc",
                schema: "reservations",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_number",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_type",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_reservations_passenger_user_id_status_created_at_utc",
                schema: "reservations",
                table: "reservations",
                columns: new[] { "passenger_user_id", "status", "created_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_reservations_passenger_user_id_status_created_at_utc",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "contact_email",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "contact_phone",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "passenger_user_id",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "whatsapp_consent_at_utc",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "document_number",
                schema: "reservations",
                table: "reservation_seats");

            migrationBuilder.DropColumn(
                name: "document_type",
                schema: "reservations",
                table: "reservation_seats");
        }
    }
}
