using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TransportPlatform.Modules.SalesPayments.Infrastructure.Persistence;
using TransportPlatform.Shared.Contracts.Health;

namespace TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;

public sealed class OutboxDispatchWorker(IServiceScopeFactory scopes, IOutboxEventPublisher publisher,
    ILogger<OutboxDispatchWorker> logger, IBackgroundWorkerHealthRegistry health) : BackgroundService
{
    private static readonly TimeSpan PollDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<SalesPaymentsDbContext>();
                await using var transaction = await db.Database.BeginTransactionAsync(stoppingToken);
                var now = DateTimeOffset.UtcNow;
                var batch = await db.OutboxMessages.FromSqlInterpolated($$"""
                    SELECT * FROM sales_payments.outbox_messages
                    WHERE processed_at_utc IS NULL AND dead_lettered_at_utc IS NULL
                      AND (next_attempt_at_utc IS NULL OR next_attempt_at_utc <= {{now}})
                    ORDER BY occurred_at_utc
                    LIMIT 20 FOR UPDATE SKIP LOCKED
                    """).ToListAsync(stoppingToken);

                foreach (var message in batch)
                {
                    try
                    {
                        await publisher.PublishAsync(message.Id, message.EventType, message.Payload, stoppingToken);
                        message.MarkProcessed(DateTimeOffset.UtcNow);
                        logger.LogInformation("Outbox event published. MessageId={MessageId} EventType={EventType}",
                            message.Id, message.EventType);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                    catch (Exception exception)
                    {
                        message.MarkPublishFailure(DateTimeOffset.UtcNow, "rabbit_publish_failed");
                        logger.LogWarning("Outbox publish failed. MessageId={MessageId} EventType={EventType} ErrorType={ErrorType}",
                            message.Id, message.EventType, exception.GetType().Name);
                    }
                }
                if (batch.Count > 0)
                    await db.SaveChangesAsync(stoppingToken);
                await transaction.CommitAsync(stoppingToken);
                health.Beat("outbox-dispatcher");
                await Task.Delay(batch.Count == 0 ? PollDelay : TimeSpan.FromMilliseconds(100), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError("Outbox dispatcher iteration failed. ErrorType={ErrorType}", exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }
}
