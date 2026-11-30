using TransportPlatform.Modules.SalesPayments.Infrastructure.Outbox;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class RabbitMqOutboxEventPublisherTests
{
    [Fact]
    public async Task UsesEventTypeAsRoutingKeyAndWaitsForBrokerConfirmation()
    {
        var transport = new RecordingOutboxRabbitTransport();
        var publisher = new RabbitMqOutboxEventPublisher(transport);
        var messageId = Guid.NewGuid();

        await publisher.PublishAsync(messageId, "OnlineSaleConfirmed", "{\"safe\":true}", CancellationToken.None);

        Assert.Equal("transport.events", transport.Exchange);
        Assert.Equal("OnlineSaleConfirmed", transport.RoutingKey);
        Assert.Equal(messageId, transport.MessageId);
        Assert.Equal("OnlineSaleConfirmed", transport.EventType);
        Assert.Equal("{\"safe\":true}", transport.Payload);
        Assert.True(transport.ConfirmationCompleted);
    }

    [Fact]
    public async Task LeavesOutboxPublishUnconfirmedWhenRabbitTransportNacks()
    {
        var publisher = new RabbitMqOutboxEventPublisher(new RecordingOutboxRabbitTransport { Fail = true });
        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(Guid.NewGuid(),
            "OnlineSaleConfirmed", "{}", CancellationToken.None));
    }

    private sealed class RecordingOutboxRabbitTransport : IOutboxRabbitTransport
    {
        public string? Exchange { get; private set; }
        public string? RoutingKey { get; private set; }
        public Guid MessageId { get; private set; }
        public string? EventType { get; private set; }
        public string? Payload { get; private set; }
        public bool ConfirmationCompleted { get; private set; }
        public bool Fail { get; init; }

        public Task PublishConfirmedAsync(string exchange, string routingKey, Guid messageId, string eventType,
            string jsonPayload, CancellationToken cancellationToken)
        {
            Exchange = exchange; RoutingKey = routingKey; MessageId = messageId;
            EventType = eventType; Payload = jsonPayload;
            if (Fail) throw new InvalidOperationException("Publisher confirmation was negative.");
            ConfirmationCompleted = true;
            return Task.CompletedTask;
        }
    }
}
