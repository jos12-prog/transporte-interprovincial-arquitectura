using System.Security.Cryptography;
using System.Text;

namespace TransportPlatform.Modules.SalesPayments.Presentation.Security;

public static class MercadoPagoWebhookSignatureValidator
{
    public static bool IsValid(string? paymentId, string? requestId, string? signature, string? secret)
    {
        if (string.IsNullOrWhiteSpace(paymentId) || string.IsNullOrWhiteSpace(requestId) ||
            string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(secret)) return false;
        string? timestamp = null;
        string? supplied = null;
        foreach (var item in signature.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) continue;
            if (parts[0].Equals("ts", StringComparison.OrdinalIgnoreCase))
            {
                if (timestamp is not null) return false;
                timestamp = parts[1];
            }
            else if (parts[0].Equals("v1", StringComparison.OrdinalIgnoreCase))
            {
                if (supplied is not null) return false;
                supplied = parts[1];
            }
        }
        if (string.IsNullOrWhiteSpace(timestamp) || string.IsNullOrWhiteSpace(supplied)) return false;
        var manifest = $"id:{paymentId.ToLowerInvariant()};request-id:{requestId};ts:{timestamp};";
        var computed = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest)))
            .ToLowerInvariant();
        var expectedBytes = Encoding.ASCII.GetBytes(computed);
        var suppliedBytes = Encoding.ASCII.GetBytes(supplied.ToLowerInvariant());
        return expectedBytes.Length == suppliedBytes.Length && CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }
}
