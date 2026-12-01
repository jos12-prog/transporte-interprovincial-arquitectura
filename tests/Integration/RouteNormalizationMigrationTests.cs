using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class RouteNormalizationMigrationTests
{
    [Fact]
    public async Task MigrationNormalizesRoutesKeepsTripMajorityCanonicalAndPreservesSearchIndex()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("route_migration")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();
        await using var db = new TransportSchedulingDbContext(new DbContextOptionsBuilder<TransportSchedulingDbContext>()
            .UseNpgsql(postgres.GetConnectionString(), options => options.MigrationsHistoryTable("__EFMigrationsHistory", "transport_scheduling"))
            .Options);

        await db.Database.GetService<IMigrator>().MigrateAsync("20261125163736_SetAgencyCatalogDefaults");
        var companyId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var agencyId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var modelId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var vehicleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var countWinner = Guid.Parse("20000000-0000-0000-0000-000000000000");
        var countLoser = Guid.Parse("10000000-0000-0000-0000-000000000000");
        var tieWinner = Guid.Parse("30000000-0000-0000-0000-000000000000");
        var tieLoser = Guid.Parse("40000000-0000-0000-0000-000000000000");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO transport_scheduling.vehicle_models (id, name, capacity, seat_layout, category, is_active)
            VALUES ({modelId}, 'Test model', 1, jsonb_build_array(jsonb_build_object('Number', 1, 'Floor', 1, 'Row', 1, 'Column', 1)), 'Test', TRUE)
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO transport_scheduling.vehicles (id, company_id, agency_id, vehicle_model_id, plate, display_name, is_active)
            VALUES ({vehicleId}, {companyId}, {agencyId}, {modelId}, 'MIG-001', 'Test vehicle', TRUE)
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO transport_scheduling.routes (id, company_id, origin_city, destination_city, is_active)
            VALUES ({countLoser}, {companyId}, 'ayacucho', 'Huanta', TRUE),
                   ({countWinner}, {companyId}, 'Ayacucho', 'Huanta', TRUE),
                   ({tieWinner}, {companyId}, 'huanta', 'San Miguel', TRUE),
                   ({tieLoser}, {companyId}, 'Huanta', 'San Miguel', TRUE)
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO transport_scheduling.trips
                (id, company_id, agency_id, route_id, vehicle_id, departure_at_utc, arrival_at_utc, price, currency,
                 origin_city_snapshot, destination_city_snapshot, vehicle_display_name_snapshot, vehicle_model_name_snapshot, status)
            VALUES ('e0000000-0000-0000-0000-000000000001', {companyId}, {agencyId}, {countWinner}, {vehicleId},
                    '2026-12-02T11:00:00Z', '2026-12-02T12:00:00Z', 10, 'PEN', 'Ayacucho', 'Huanta', 'Test vehicle', 'Test model', 'Scheduled'),
                   ('e0000000-0000-0000-0000-000000000002', {companyId}, {agencyId}, {countWinner}, {vehicleId},
                    '2026-12-03T11:00:00Z', '2026-12-03T12:00:00Z', 10, 'PEN', 'Ayacucho', 'Huanta', 'Test vehicle', 'Test model', 'Scheduled')
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO transport_scheduling.fares (id, company_id, route_id, type, valid_from, valid_to, price, currency, is_active)
            VALUES ('f0000000-0000-0000-0000-000000000001', {companyId}, {countLoser}, 'Special', '2026-12-01', '2026-12-03', 20, 'PEN', TRUE)
            """);

        await db.Database.MigrateAsync();

        var countWinnerTrips = await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM transport_scheduling.trips WHERE route_id = {countWinner}").SingleAsync();
        var losingRouteActive = await db.Database.SqlQuery<bool>($"SELECT is_active AS \"Value\" FROM transport_scheduling.routes WHERE id = {countLoser}").SingleAsync();
        var tieWinnerActive = await db.Database.SqlQuery<bool>($"SELECT is_active AS \"Value\" FROM transport_scheduling.routes WHERE id = {tieWinner}").SingleAsync();
        var tieLoserActive = await db.Database.SqlQuery<bool>($"SELECT is_active AS \"Value\" FROM transport_scheduling.routes WHERE id = {tieLoser}").SingleAsync();
        var canonicalName = await db.Database.SqlQuery<string>($"SELECT origin_city AS \"Value\" FROM transport_scheduling.routes WHERE id = {countWinner}").SingleAsync();
        var canonicalKey = await db.Database.SqlQuery<string>($"SELECT origin_key AS \"Value\" FROM transport_scheduling.routes WHERE id = {countWinner}").SingleAsync();
        var fareActive = await db.Database.SqlQueryRaw<bool>("SELECT is_active AS \"Value\" FROM transport_scheduling.fares WHERE id = 'f0000000-0000-0000-0000-000000000001'").SingleAsync();
        var historicalFareName = await db.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM transport_scheduling.fares WHERE id = 'f0000000-0000-0000-0000-000000000001'").SingleAsync();
        var indexes = await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM pg_indexes
            WHERE schemaname = 'transport_scheduling'
              AND indexname IN ('IX_routes_origin_city_destination_city', 'UX_routes_company_origin_key_destination_key_active')
              AND indexdef ILIKE '%USING btree%'
            """).SingleAsync();

        Assert.Equal(2, countWinnerTrips);
        Assert.False(losingRouteActive);
        Assert.True(tieWinnerActive);
        Assert.False(tieLoserActive);
        Assert.Equal("Ayacucho", canonicalName);
        Assert.Equal("AYACUCHO", canonicalKey);
        Assert.False(fareActive);
        Assert.Equal("Tarifa especial histórica", historicalFareName);
        Assert.Equal(2, indexes);

        await db.Database.MigrateAsync();
        Assert.Equal(2, await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM transport_scheduling.trips WHERE route_id = {countWinner}").SingleAsync());
    }
}
