using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure.Persistence;
using TransportPlatform.Modules.Reservations.Infrastructure.Persistence;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Modules.TransportScheduling.Infrastructure.Persistence;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class ModuleSchemaMigrationTests
{
    [Fact]
    public async Task ModuleMigrationsCanApplyAndRevertWithoutCrossSchemaForeignKeys()
    {
        await using var postgres = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("tripsearch")
            .WithUsername("test")
            .WithPassword("test-password")
            .Build();
        await postgres.StartAsync();

        var connectionString = postgres.GetConnectionString();
        await using var companies = new CompaniesAgenciesDbContext(
            new DbContextOptionsBuilder<CompaniesAgenciesDbContext>()
                .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "companies_agencies"))
                .Options);
        await using var scheduling = new TransportSchedulingDbContext(
            new DbContextOptionsBuilder<TransportSchedulingDbContext>()
                .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "transport_scheduling"))
                .Options);
        await using var reservations = new ReservationsDbContext(
            new DbContextOptionsBuilder<ReservationsDbContext>()
                .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "reservations"))
                .Options);
        await using var salesPayments = new SalesPaymentsDbContext(
            new DbContextOptionsBuilder<SalesPaymentsDbContext>()
                .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "sales_payments"))
                .Options);
        await using var auditNotifications = new AuditNotificationsDbContext(
            new DbContextOptionsBuilder<AuditNotificationsDbContext>()
                .UseNpgsql(connectionString, options => options.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "audit_notifications"))
                .Options);

        await companies.Database.MigrateAsync();
        await scheduling.Database.MigrateAsync();
        await reservations.Database.MigrateAsync();
        await salesPayments.Database.MigrateAsync();
        await auditNotifications.Database.MigrateAsync();

        Assert.NotEmpty(await companies.Database.GetAppliedMigrationsAsync());
        Assert.NotEmpty(await scheduling.Database.GetAppliedMigrationsAsync());
        Assert.NotEmpty(await reservations.Database.GetAppliedMigrationsAsync());
        Assert.NotEmpty(await salesPayments.Database.GetAppliedMigrationsAsync());
        Assert.NotEmpty(await auditNotifications.Database.GetAppliedMigrationsAsync());
        Assert.Equal(1, await CountTableAsync(companies, "companies_agencies", "companies"));
        Assert.Equal(1, await CountTableAsync(scheduling, "transport_scheduling", "trips"));
        Assert.Equal(1, await CountTableAsync(reservations, "reservations", "trip_seats"));
        Assert.Equal(1, await CountTableAsync(salesPayments, "sales_payments", "sales"));
        Assert.Equal(1, await CountTableAsync(salesPayments, "sales_payments", "payments"));
        Assert.Equal(1, await CountTableAsync(salesPayments, "sales_payments", "outbox_messages"));
        Assert.Equal(1, await CountTableAsync(auditNotifications, "audit_notifications", "notification_deliveries"));
        Assert.Equal(5, await CountColumnsAsync(salesPayments, "sales_payments", "outbox_messages",
            "attempt_count", "next_attempt_at_utc", "last_error", "dead_lettered_at_utc", "processed_at_utc"));
        const string notificationDeliveryUniqueIndex = """
            SELECT COUNT(*)::int AS "Value" FROM pg_indexes
            WHERE schemaname = 'audit_notifications'
              AND indexname = 'UX_notification_deliveries_message_recipient'
              AND indexdef ILIKE '%UNIQUE%'
            """;
        Assert.Equal(1, await auditNotifications.Database.SqlQueryRaw<int>(notificationDeliveryUniqueIndex).SingleAsync());
        Assert.Equal(4, await CountColumnsAsync(reservations, "reservations", "reservations",
            "passenger_user_id", "contact_email", "contact_phone", "whatsapp_consent_at_utc"));
        Assert.Equal(2, await CountColumnsAsync(reservations, "reservations", "reservation_seats",
            "document_type", "document_number"));
        Assert.Equal(9, await CountColumnsAsync(salesPayments, "sales_payments", "payments",
            "reservation_id", "passenger_user_id", "client_request_id", "provider_order_id", "provider_payment_id", "created_at_utc",
            "approved_at_utc", "refunded_at_utc", "user_message"));
        Assert.Equal(2, await CountColumnsAsync(salesPayments, "sales_payments", "sales",
            "passenger_user_id", "channel"));
        const string onlinePaymentIndexes = """
            SELECT COUNT(*)::int AS "Value"
            FROM pg_indexes
            WHERE (schemaname = 'sales_payments' AND indexname IN (
                    'UX_payments_provider_order_id',
                    'UX_payments_provider_payment_id',
                    'UX_payments_passenger_reservation_request',
                    'UX_payments_pending_reservation'))
               OR (schemaname = 'reservations'
                    AND indexname = 'IX_reservations_passenger_user_id_status_created_at_utc')
            """;
        Assert.Equal(5, await salesPayments.Database.SqlQueryRaw<int>(onlinePaymentIndexes).SingleAsync());
        const string requiredBtreeIndexes = """
            SELECT COUNT(*)::int AS "Value"
            FROM pg_indexes
            WHERE indexdef ILIKE '%USING btree%'
              AND ((schemaname = 'transport_scheduling' AND indexname = 'IX_routes_origin_city_destination_city')
                OR (schemaname = 'transport_scheduling' AND indexname = 'IX_trips_route_id_departure_at_utc')
                OR (schemaname = 'reservations' AND indexname = 'IX_trip_seats_trip_id_status'))
            """;
        Assert.Equal(3, await companies.Database.SqlQueryRaw<int>(requiredBtreeIndexes).SingleAsync());

        const string crossSchemaForeignKeys = """
            SELECT COUNT(*)::int AS "Value"
            FROM pg_constraint AS constraint_info
            JOIN pg_class AS source_table ON source_table.oid = constraint_info.conrelid
            JOIN pg_namespace AS source_schema ON source_schema.oid = source_table.relnamespace
            JOIN pg_class AS target_table ON target_table.oid = constraint_info.confrelid
            JOIN pg_namespace AS target_schema ON target_schema.oid = target_table.relnamespace
            WHERE constraint_info.contype = 'f'
              AND source_schema.nspname IN ('companies_agencies', 'transport_scheduling', 'reservations', 'sales_payments', 'audit_notifications')
              AND target_schema.nspname <> source_schema.nspname
            """;
        Assert.Equal(0, await companies.Database.SqlQueryRaw<int>(crossSchemaForeignKeys).SingleAsync());

        const string salesUniqueIndexes = """
            SELECT COUNT(*)::int AS "Value"
            FROM pg_indexes
            WHERE schemaname = 'sales_payments'
              AND indexdef ILIKE '%UNIQUE%'
              AND indexname IN ('UX_sales_sale_code', 'UX_sales_agency_client_request')
            """;
        Assert.Equal(2, await salesPayments.Database.SqlQueryRaw<int>(salesUniqueIndexes).SingleAsync());

        await reservations.Database.GetService<IMigrator>().MigrateAsync("0");
        await salesPayments.Database.GetService<IMigrator>().MigrateAsync("0");
        await auditNotifications.Database.GetService<IMigrator>().MigrateAsync("0");
        await scheduling.Database.GetService<IMigrator>().MigrateAsync("0");
        await companies.Database.GetService<IMigrator>().MigrateAsync("0");
        await companies.Database.MigrateAsync();
        await scheduling.Database.MigrateAsync();
        await reservations.Database.MigrateAsync();
        await salesPayments.Database.MigrateAsync();
        await auditNotifications.Database.MigrateAsync();
    }

    private static Task<int> CountTableAsync(DbContext context, string schema, string table)
    {
        var sql = $"SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables " +
                  $"WHERE table_schema = '{schema}' AND table_name = '{table}'";
        return context.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    private static Task<int> CountColumnsAsync(
        DbContext context,
        string schema,
        string table,
        params string[] columns)
    {
        var columnList = string.Join(", ", columns.Select(column => $"'{column}'"));
        var sql = $"SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns " +
                  $"WHERE table_schema = '{schema}' AND table_name = '{table}' AND column_name IN ({columnList})";
        return context.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }
}
