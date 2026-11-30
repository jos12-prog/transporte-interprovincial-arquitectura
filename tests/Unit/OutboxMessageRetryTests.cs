using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class OutboxMessageRetryTests
{
    [Fact]
    public void SchedulesExponentialRetryAndStopsAtMaximum()
    {
        var now = DateTimeOffset.UtcNow;
        var message = new OutboxMessage(Guid.NewGuid(), "OnlineSaleConfirmed", "{}", now);
        message.MarkPublishFailure(now, "rabbit_publish_failed", maxAttempts: 2);

        Assert.Equal(1, message.AttemptCount);
        Assert.Equal(now.AddSeconds(2), message.NextAttemptAtUtc);
        Assert.Equal("rabbit_publish_failed", message.LastError);

        message.MarkPublishFailure(now.AddSeconds(2), "rabbit_publish_failed", maxAttempts: 2);
        Assert.Equal(2, message.AttemptCount);
        Assert.Equal(now.AddSeconds(2), message.DeadLetteredAtUtc);
        Assert.Null(message.NextAttemptAtUtc);
    }
}
