using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Application.UseCases;
using TransportPlatform.Modules.AuditNotifications.Domain.Enums;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.Persistence;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.RabbitMq;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Health;
using TransportPlatform.Shared.Infrastructure.Health;
using Xunit;

namespace TransportPlatform.Integration.Tests;

public sealed class WhatsAppOutboxPipelineTests
{
    [Fact]
    public async Task OutboxEventIsDeliveredOnceAndDuplicateIsSkippedByDeliveryRepository()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").WithDatabase("notify")
            .WithUsername("test").WithPassword("test-password").Build();
        await using var rabbit = new RabbitMqBuilder().WithImage("rabbitmq:3-management").WithUsername("test").WithPassword("test-password").Build();
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());

        var gateway = new RecordingNotificationGateway();
        using var host = await StartHostAsync(postgres.GetConnectionString(), rabbit.Hostname,
            rabbit.GetMappedPublicPort(5672), gateway);
        var messageId = Guid.NewGuid();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            db.OutboxMessages.Add(new OutboxMessage(messageId, "OnlineSaleConfirmed", Payload(messageId, true), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }
        await host.StartAsync();

        await WaitForDeliveryAsync(host.Services, messageId, NotificationDeliveryStatus.Sent);
        var countingPublisher = host.Services.GetRequiredService<CountingOutboxEventPublisher>();
        Assert.Equal(1, countingPublisher.PublishCount);
        var publisher = host.Services.GetRequiredService<IOutboxEventPublisher>();
        await publisher.PublishAsync(messageId, "OnlineSaleConfirmed", Payload(messageId, true), CancellationToken.None);
        await Task.Delay(500);

        Assert.Single(gateway.Requests);
        Assert.Equal(2, countingPublisher.PublishCount);
        await host.StopAsync();
    }

    [Fact]
    public async Task NoConsentIsPersistedAsSkippedWithoutGatewayCall()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").WithDatabase("notify_skip")
            .WithUsername("test").WithPassword("test-password").Build();
        await using var rabbit = new RabbitMqBuilder().WithImage("rabbitmq:3-management").WithUsername("test").WithPassword("test-password").Build();
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());
        var gateway = new RecordingNotificationGateway();
        using var host = await StartHostAsync(postgres.GetConnectionString(), rabbit.Hostname,
            rabbit.GetMappedPublicPort(5672), gateway);
        var messageId = Guid.NewGuid();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            db.OutboxMessages.Add(new OutboxMessage(messageId, "OnlineSaleConfirmed", Payload(messageId, false), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }
        await host.StartAsync();

        await WaitForDeliveryAsync(host.Services, messageId, NotificationDeliveryStatus.Skipped);
        Assert.Empty(gateway.Requests);
        await host.StopAsync();
    }

    [Fact]
    public async Task RabbitUnavailableLeavesOutboxUnprocessedAndSchedulesRetry()
    {
        await using var postgres = new PostgreSqlBuilder().WithImage("postgres:16").WithDatabase("notify_retry")
            .WithUsername("test").WithPassword("test-password").Build();
        await using var rabbit = new RabbitMqBuilder().WithImage("rabbitmq:3-management").WithUsername("test").WithPassword("test-password").Build();
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());
        var gateway = new RecordingNotificationGateway();
        using var host = await StartHostAsync(postgres.GetConnectionString(), rabbit.Hostname,
            rabbit.GetMappedPublicPort(5672), gateway);
        await host.StartAsync();
        await rabbit.StopAsync();
        var messageId = Guid.NewGuid();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            db.OutboxMessages.Add(new OutboxMessage(messageId, "OnlineSaleConfirmed", Payload(messageId, true), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        var until = DateTimeOffset.UtcNow.AddSeconds(20);
        while (DateTimeOffset.UtcNow < until)
        {
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
            var message = await db.OutboxMessages.SingleAsync(item => item.Id == messageId);
            if (message.AttemptCount > 0)
            {
                Assert.Null(message.ProcessedAtUtc);
                Assert.NotNull(message.NextAttemptAtUtc);
                await host.StopAsync();
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException("The unavailable RabbitMQ broker did not schedule an Outbox retry.");
    }

    private static async Task<IHost> StartHostAsync(string connectionString, string rabbitHost, int rabbitPort,
        RecordingNotificationGateway gateway)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RABBITMQ_HOST"] = rabbitHost,
            ["RABBITMQ_PORT"] = rabbitPort.ToString(),
            ["RABBITMQ_USER"] = "test",
            ["RABBITMQ_PASSWORD"] = "test-password"
        }).Build();
        var options = new DbContextOptionsBuilder<SalesPaymentsDbContext>().UseNpgsql(connectionString, pg =>
            pg.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments")).Options;
        var deliveryOptions = new DbContextOptionsBuilder<AuditNotificationsDbContext>().UseNpgsql(connectionString, pg =>
            pg.MigrationsHistoryTable("__EFMigrationsHistory", "audit_notifications")).Options;
        await using (var sales = new SalesPaymentsDbContext(options)) await sales.Database.MigrateAsync();
        await using (var deliveries = new AuditNotificationsDbContext(deliveryOptions)) await deliveries.Database.MigrateAsync();

        return new HostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton<IConfiguration>(configuration);
            services.AddLogging(builder => builder.AddDebug());
            services.AddSingleton<IBackgroundWorkerHealthRegistry, BackgroundWorkerHealthRegistry>();
            services.AddDbContext<SalesPaymentsDbContext>(builder => builder.UseNpgsql(connectionString, pg =>
                pg.MigrationsHistoryTable("__EFMigrationsHistory", "sales_payments")));
            services.AddDbContext<AuditNotificationsDbContext>(builder => builder.UseNpgsql(connectionString, pg =>
                pg.MigrationsHistoryTable("__EFMigrationsHistory", "audit_notifications")));
            services.AddScoped<INotificationDeliveryRepository, EfNotificationDeliveryRepository>();
            services.AddSingleton<INotificationGateway>(gateway);
            services.AddScoped<ProcessOnlineSaleConfirmedUseCase>();
            services.AddSingleton<IOutboxRabbitTransport, RabbitMqOutboxTransport>();
            services.AddSingleton<RabbitMqOutboxEventPublisher>();
            services.AddSingleton<CountingOutboxEventPublisher>();
            services.AddSingleton<IOutboxEventPublisher>(provider => provider.GetRequiredService<CountingOutboxEventPublisher>());
            services.AddHostedService<OutboxDispatchWorker>();
            services.AddSingleton<IHostedService>(provider => new OutboxDispatchWorker(
                provider.GetRequiredService<IServiceScopeFactory>(), provider.GetRequiredService<IOutboxEventPublisher>(),
                provider.GetRequiredService<ILogger<OutboxDispatchWorker>>(),
                provider.GetRequiredService<IBackgroundWorkerHealthRegistry>()));
            services.AddHostedService<RabbitMqNotificationConsumer>();
        }).Build();
    }

    private static async Task WaitForDeliveryAsync(IServiceProvider services, Guid messageId, NotificationDeliveryStatus status)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(20);
        while (DateTimeOffset.UtcNow < until)
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AuditNotificationsDbContext>();
            if (await db.NotificationDeliveries.AnyAsync(item => item.MessageId == messageId && item.Status == status)) return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Expected notification delivery state {status} was not reached.");
    }

    private static string Payload(Guid id, bool consent) => JsonSerializer.Serialize(new
    {
        saleCode = "RA-V000001",
        notification = new
        {
            whatsappConsent = consent,
            passengerFirstName = consent ? "Test" : null,
            contactPhone = consent ? "912345678" : null,
            origin = "Ayacucho",
            destination = "Huanta",
            departureAtUtc = DateTimeOffset.Parse("2026-12-01T12:00:00Z"),
            seatNumbers = new[] { 1, 2 }
        }
    });

    private sealed class RecordingNotificationGateway : INotificationGateway
    {
        public List<NotificationTemplateRequest> Requests { get; } = [];
        public Task<NotificationGatewayResult> SendTemplateAsync(NotificationTemplateRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new NotificationGatewayResult(true, false, $"wamid.test.{Requests.Count}"));
        }
    }

    private sealed class CountingOutboxEventPublisher(RabbitMqOutboxEventPublisher inner) : IOutboxEventPublisher
    {
        private int _publishCount;
        public int PublishCount => Volatile.Read(ref _publishCount);
        public async Task PublishAsync(Guid messageId, string eventType, string payload, CancellationToken cancellationToken)
        {
            await inner.PublishAsync(messageId, eventType, payload, cancellationToken);
            Interlocked.Increment(ref _publishCount);
        }
    }
}
