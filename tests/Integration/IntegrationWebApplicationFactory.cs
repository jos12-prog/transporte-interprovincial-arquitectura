using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.Redis;

namespace TransportPlatform.Integration.Tests;

/// <summary>Starts the host with isolated test credentials and container-specific endpoints.</summary>
internal sealed class IntegrationWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _keyDirectory;
    private readonly Dictionary<string, string?> _settings;
    private readonly Dictionary<string, string?> _previousEnvironment;
    private readonly RedisContainer? _redis;

    public IntegrationWebApplicationFactory(IReadOnlyDictionary<string, string?> overrides)
    {
        _keyDirectory = Path.Combine(Path.GetTempPath(), $"transport-host-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_keyDirectory);
        using var rsa = RSA.Create(2048);
        var privateKeyPath = Path.Combine(_keyDirectory, "private.pem");
        var publicKeyPath = Path.Combine(_keyDirectory, "public.pem");
        File.WriteAllText(privateKeyPath, rsa.ExportRSAPrivateKeyPem());
        File.WriteAllText(publicKeyPath, rsa.ExportRSAPublicKeyPem());

        _settings = new Dictionary<string, string?>
        {
            ["JWT_ISSUER"] = "transport-integration-tests",
            ["JWT_SIGNING_PRIVATE_KEY_PATH"] = privateKeyPath,
            ["JWT_SIGNING_PUBLIC_KEY_PATH"] = publicKeyPath,
            ["LOGIN_ATTEMPT_HMAC_KEY"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ["IDENTITY_SEED_SUPER_ADMIN_PASSWORD"] = "Integration-superadmin-password",
            ["IDENTITY_SEED_AGENCY_ADMIN_PASSWORD"] = "Integration-agencyadmin-password",
            ["IDENTITY_SEED_AGENT_PASSWORD"] = "Integration-agent-password",
            ["WHATSAPP_PROVIDER"] = "Fake"
        };
        foreach (var (key, value) in overrides) _settings[key] = value;

        // Los límites por IP viven en Redis (add-api-replicas): sin Redis, login responde 503.
        // Si la prueba no trae su propio Redis, se levanta uno aislado para esta instancia.
        if (!overrides.ContainsKey("REDIS_HOST"))
        {
            _redis = new RedisBuilder().WithImage("redis:7").Build();
            _redis.StartAsync().GetAwaiter().GetResult();
            _settings["REDIS_HOST"] = _redis.Hostname;
            _settings["REDIS_PORT"] = _redis.GetMappedPublicPort(6379).ToString();
        }

        _previousEnvironment = _settings.Keys.ToDictionary(
            key => key,
            key => Environment.GetEnvironmentVariable(key, EnvironmentVariableTarget.Process));
        foreach (var (key, value) in _settings)
            Environment.SetEnvironmentVariable(key, value, EnvironmentVariableTarget.Process);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(_settings));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var (key, value) in _previousEnvironment)
            Environment.SetEnvironmentVariable(key, value, EnvironmentVariableTarget.Process);
        if (Directory.Exists(_keyDirectory)) Directory.Delete(_keyDirectory, recursive: true);
        _redis?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
