using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImproveAdminOperationsRouteKeysAndFareName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_routes_company_id_origin_city_destination_city",
                schema: "transport_scheduling",
                table: "routes");

            migrationBuilder.AddColumn<string>(
                name: "destination_key",
                schema: "transport_scheduling",
                table: "routes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "origin_key",
                schema: "transport_scheduling",
                table: "routes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "name",
                schema: "transport_scheduling",
                table: "fares",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE transport_scheduling.routes
                SET origin_city = initcap(regexp_replace(btrim(origin_city), '[[:space:]]+', ' ', 'g')),
                    destination_city = initcap(regexp_replace(btrim(destination_city), '[[:space:]]+', ' ', 'g'));
                UPDATE transport_scheduling.routes
                SET origin_key = upper(regexp_replace(translate(lower(origin_city), 'áéíóúüñ', 'aeiouun'), '[[:space:]]+', '', 'g')),
                    destination_key = upper(regexp_replace(translate(lower(destination_city), 'áéíóúüñ', 'aeiouun'), '[[:space:]]+', '', 'g'));
                UPDATE transport_scheduling.fares
                SET name = 'Tarifa especial histórica'
                WHERE type = 'Special' AND (name IS NULL OR btrim(name) = '');
                """);

            migrationBuilder.Sql("""
                WITH trip_counts AS (
                    SELECT route_id, count(*) AS trip_count
                    FROM transport_scheduling.trips
                    GROUP BY route_id
                ), ranked AS (
                    SELECT r.id AS duplicate_id,
                           first_value(r.id) OVER (
                               PARTITION BY r.company_id, r.origin_key, r.destination_key
                               ORDER BY coalesce(tc.trip_count, 0) DESC, r.id ASC
                           ) AS canonical_id,
                           row_number() OVER (
                               PARTITION BY r.company_id, r.origin_key, r.destination_key
                               ORDER BY coalesce(tc.trip_count, 0) DESC, r.id ASC
                           ) AS rank
                    FROM transport_scheduling.routes r
                    LEFT JOIN trip_counts tc ON tc.route_id = r.id
                )
                UPDATE transport_scheduling.trips t
                SET route_id = ranked.canonical_id
                FROM ranked
                WHERE ranked.rank > 1 AND t.route_id = ranked.duplicate_id;

                WITH trip_counts AS (
                    SELECT route_id, count(*) AS trip_count
                    FROM transport_scheduling.trips
                    GROUP BY route_id
                ), ranked AS (
                    SELECT r.id AS duplicate_id,
                           row_number() OVER (
                               PARTITION BY r.company_id, r.origin_key, r.destination_key
                               ORDER BY coalesce(tc.trip_count, 0) DESC, r.id ASC
                           ) AS rank
                    FROM transport_scheduling.routes r
                    LEFT JOIN trip_counts tc ON tc.route_id = r.id
                )
                UPDATE transport_scheduling.fares f
                SET is_active = FALSE
                FROM ranked
                WHERE ranked.rank > 1 AND f.route_id = ranked.duplicate_id AND f.is_active = TRUE;

                WITH trip_counts AS (
                    SELECT route_id, count(*) AS trip_count
                    FROM transport_scheduling.trips
                    GROUP BY route_id
                ), ranked AS (
                    SELECT r.id,
                           row_number() OVER (
                               PARTITION BY r.company_id, r.origin_key, r.destination_key
                               ORDER BY coalesce(tc.trip_count, 0) DESC, r.id ASC
                           ) AS rank
                    FROM transport_scheduling.routes r
                    LEFT JOIN trip_counts tc ON tc.route_id = r.id
                )
                UPDATE transport_scheduling.routes r
                SET is_active = FALSE
                FROM ranked
                WHERE ranked.rank > 1 AND r.id = ranked.id AND r.is_active = TRUE;
                """);

            migrationBuilder.CreateIndex(
                name: "UX_routes_company_origin_key_destination_key_active",
                schema: "transport_scheduling",
                table: "routes",
                columns: new[] { "company_id", "origin_key", "destination_key" },
                unique: true,
                filter: "is_active = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_routes_company_origin_key_destination_key_active",
                schema: "transport_scheduling",
                table: "routes");

            migrationBuilder.DropColumn(
                name: "destination_key",
                schema: "transport_scheduling",
                table: "routes");

            migrationBuilder.DropColumn(
                name: "origin_key",
                schema: "transport_scheduling",
                table: "routes");

            migrationBuilder.DropColumn(
                name: "name",
                schema: "transport_scheduling",
                table: "fares");

            migrationBuilder.CreateIndex(
                name: "IX_routes_company_id_origin_city_destination_city",
                schema: "transport_scheduling",
                table: "routes",
                columns: new[] { "company_id", "origin_city", "destination_city" },
                unique: true,
                filter: "is_active = TRUE");
        }
    }
}
