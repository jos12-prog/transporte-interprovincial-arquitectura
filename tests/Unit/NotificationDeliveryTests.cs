using TransportPlatform.Modules.AuditNotifications.Domain.Entities;
using TransportPlatform.Modules.AuditNotifications.Domain.Enums;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class NotificationDeliveryTests
{
    [Fact]
    public void DeliveryTransitionsFromProcessingToSentOnlyOnce()
    {
        var now = DateTimeOffset.UtcNow;
        var delivery = new NotificationDelivery(Guid.NewGuid(), "hashed-recipient", now);

        delivery.MarkSent("wamid.test", now.AddSeconds(1));

        Assert.Equal(NotificationDeliveryStatus.Sent, delivery.Status);
        Assert.Equal("wamid.test", delivery.MetaMessageId);
        Assert.Throws<InvalidOperationException>(() => delivery.MarkSkipped(now.AddSeconds(2)));
    }

    [Fact]
    public void DeliveryRejectsEmptyIdentifiersAndSanitizesErrorLength()
    {
        Assert.Throws<ArgumentException>(() => new NotificationDelivery(Guid.Empty, "hash", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new NotificationDelivery(Guid.NewGuid(), " ", DateTimeOffset.UtcNow));

        var delivery = new NotificationDelivery(Guid.NewGuid(), "hash", DateTimeOffset.UtcNow);
        delivery.MarkFailed(new string('x', 700), DateTimeOffset.UtcNow);
        Assert.Equal(NotificationDeliveryStatus.Failed, delivery.Status);
        Assert.Equal(500, delivery.LastError!.Length);
    }
}
