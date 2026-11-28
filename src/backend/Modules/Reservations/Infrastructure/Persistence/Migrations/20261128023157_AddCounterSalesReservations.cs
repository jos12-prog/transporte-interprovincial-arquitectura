using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.Reservations.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCounterSalesReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "hold_token_hash",
                schema: "reservations",
                table: "reservations",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "expires_at_utc",
                schema: "reservations",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<string>(
                name: "channel",
                schema: "reservations",
                table: "reservations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Digital");

            migrationBuilder.AddColumn<string>(
                name: "dni",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "first_name",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_name",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                schema: "reservations",
                table: "reservation_seats",
                type: "character varying(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tickets",
                schema: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tickets", x => x.id);
                    table.ForeignKey(
                        name: "FK_tickets_reservation_seats_reservation_seat_id",
                        column: x => x.reservation_seat_id,
                        principalSchema: "reservations",
                        principalTable: "reservation_seats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tickets_reservation_seat_id",
                schema: "reservations",
                table: "tickets",
                column: "reservation_seat_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_tickets_ticket_code",
                schema: "reservations",
                table: "tickets",
                column: "ticket_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tickets",
                schema: "reservations");

            migrationBuilder.DropColumn(
                name: "channel",
                schema: "reservations",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "dni",
                schema: "reservations",
                table: "reservation_seats");

            migrationBuilder.DropColumn(
                name: "first_name",
                schema: "reservations",
                table: "reservation_seats");

            migrationBuilder.DropColumn(
                name: "last_name",
                schema: "reservations",
                table: "reservation_seats");

            migrationBuilder.DropColumn(
                name: "phone",
                schema: "reservations",
                table: "reservation_seats");

            migrationBuilder.AlterColumn<string>(
                name: "hold_token_hash",
                schema: "reservations",
                table: "reservations",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "expires_at_utc",
                schema: "reservations",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);
        }
    }
}
