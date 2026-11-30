using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using TransportPlatform.Modules.AuditNotifications.Application.Contracts;
using TransportPlatform.Modules.AuditNotifications.Infrastructure.WhatsApp;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class WhatsAppNotificationAdapterTests
{
    [Fact]
    public async Task SendsTemplateWithSixParametersAndReturnsMetaMessageId()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"messages\":[{\"id\":\"wamid.123\"}]}", Encoding.UTF8, "application/json")
        });
        var adapter = Create(handler);
        var result = await adapter.SendTemplateAsync(Request());

        Assert.True(result.Succeeded);
        Assert.Equal("wamid.123", result.ProviderMessageId);
        Assert.Equal("Bearer secret-test-token", handler.Authorization);
        Assert.Equal("https://graph.facebook.com/v27.0/phone-id/messages", handler.RequestUri!.ToString());
        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal("whatsapp", json.RootElement.GetProperty("messaging_product").GetString());
        Assert.Equal("template", json.RootElement.GetProperty("type").GetString());
        var parameters = json.RootElement.GetProperty("template").GetProperty("components")[0]
            .GetProperty("parameters");
        Assert.Equal(6, parameters.GetArrayLength());
        Assert.Equal("03/12/2026 08:00", parameters[3].GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task ClassifiesProviderFailuresWithoutReturningBody(HttpStatusCode status, bool retryable)
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent("sensitive provider response")
        });
        var result = await Create(handler).SendTemplateAsync(Request());
        Assert.False(result.Succeeded);
        Assert.Equal(retryable, result.Retryable);
        Assert.DoesNotContain("sensitive", result.SafeErrorCode ?? string.Empty);
        Assert.Contains(((int)status).ToString(), result.SafeErrorCode);
    }

    [Fact]
    public void ConvertsAndMasksPeruvianPhone()
    {
        Assert.Equal("51912345678", WhatsAppPrivacy.ToE164WithoutPlus("912345678"));
        Assert.Equal("******678", WhatsAppPrivacy.MaskPhone("51912345678"));
        Assert.Throws<ArgumentException>(() => WhatsAppPrivacy.ToE164WithoutPlus("812345678"));
    }

    [Fact]
    public async Task FakeGatewaySucceedsAndLogsOnlyMaskedPhone()
    {
        var logger = new CapturingLogger();
        var gateway = new FakeNotificationGateway(logger);
        var result = await gateway.SendTemplateAsync(Request());

        Assert.True(result.Succeeded);
        Assert.StartsWith("wamid.fake.", result.ProviderMessageId);
        Assert.Contains("******678", logger.Message);
        Assert.DoesNotContain("51912345678", logger.Message);
    }

    private static WhatsAppNotificationAdapter Create(RecordingHandler handler)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://graph.facebook.com/") };
        return new WhatsAppNotificationAdapter(client,
            new WhatsAppOptions("secret-test-token", "phone-id"));
    }

    private static NotificationTemplateRequest Request() => new("51912345678", "pasaje_confirmado", "es",
        ["Ana", "Ayacucho", "Huanta", "03/12/2026 08:00", "12, 13", "RA-V000001"]);

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public string? Authorization { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Authorization = request.Headers.Authorization?.ToString();
            RequestUri = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return responseFactory(request);
        }
    }

    private sealed class CapturingLogger : ILogger<FakeNotificationGateway>
    {
        public string Message { get; private set; } = string.Empty;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Message = formatter(state, exception);
    }
}
