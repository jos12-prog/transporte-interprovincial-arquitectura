using System.Security.Cryptography;
using System.Text;
using TransportPlatform.Modules.SalesPayments.Presentation.Security;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class MercadoPagoWebhookSignatureValidatorTests
{
    [Fact]
    public void AcceptsOfficialManifestAndRejectsChangedSignatureInputs()
    {
        const string secret = "webhook-test-secret";
        const string paymentId = "PAY-123";
        const string requestId = "request-456";
        const string timestamp = "1730000000";
        var manifest = $"id:{paymentId.ToLowerInvariant()};request-id:{requestId};ts:{timestamp};";
        var digest = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();
        var signature = $"ts={timestamp},v1={digest}";

        Assert.True(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, signature, secret));
        Assert.False(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, $"ts={timestamp},v1={digest[..^1]}0", secret));
        Assert.False(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, $"ts=1730000001,v1={digest}", secret));
        Assert.False(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, null, signature, secret));
        Assert.False(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, signature, null));
        Assert.False(MercadoPagoWebhookSignatureValidator.IsValid(paymentId, requestId, $"ts={timestamp},ts={timestamp},v1={digest}", secret));
    }
}
