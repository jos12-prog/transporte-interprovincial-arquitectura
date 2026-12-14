using System.Text.Json;
using System.Reflection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RedisRateLimiting;
using StackExchange.Redis;
using Microsoft.OpenApi.Models;
using Serilog;
using TransportPlatform.Modules.AuditNotifications.Infrastructure;
using TransportPlatform.Modules.AuditNotifications.Presentation;
using TransportPlatform.Modules.CompaniesAgencies.Infrastructure;
using TransportPlatform.Modules.CompaniesAgencies.Presentation;
using TransportPlatform.Modules.IdentityAccess.Infrastructure;
using TransportPlatform.Modules.IdentityAccess.Infrastructure.Security;
using TransportPlatform.Modules.IdentityAccess.Presentation;
using TransportPlatform.Modules.IdentityAccess.Presentation.Authorization;
using TransportPlatform.Modules.QueriesReports.Infrastructure;
using TransportPlatform.Modules.QueriesReports.Presentation;
using TransportPlatform.Modules.Reservations.Infrastructure;
using TransportPlatform.Modules.Reservations.Presentation;
using TransportPlatform.Modules.SalesPayments.Infrastructure;
using TransportPlatform.Modules.SalesPayments.Presentation;
using TransportPlatform.Modules.TransportScheduling.Infrastructure;
using TransportPlatform.Modules.TransportScheduling.Presentation;
using TransportPlatform.Shared.Infrastructure;
using TransportPlatform.Host;

var builder = WebApplication.CreateBuilder(args);
var postgresConnectionString = builder.Configuration["POSTGRES_CONNECTION_STRING"];
if (!string.IsNullOrWhiteSpace(postgresConnectionString))
{
    builder.Configuration["POSTGRES_CONNECTION_STRING"] = PostgresPoolConfiguration.WithMaximumPoolSize(
        postgresConnectionString,
        builder.Configuration["API_DB_POOL_SIZE"]);
}
var trustedForwardedNetworks = builder.Configuration["FORWARDED_TRUSTED_NETWORKS"] ?? "172.29.0.0/24";
var forwardedLimit = ForwardedHeadersConfiguration.ParseForwardLimit(builder.Configuration["FORWARDED_LIMIT"]);
var exposeInstanceId = bool.TryParse(builder.Configuration["EXPOSE_INSTANCE_ID"], out var expose) && expose;
var redisConnectionString = $"{builder.Configuration["REDIS_HOST"] ?? "redis"}:{builder.Configuration["REDIS_PORT"] ?? "6379"},abortConnect=false,connectTimeout=500,syncTimeout=500,asyncTimeout=500,connectRetry=0";
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = forwardedLimit;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
    foreach (var entry in trustedForwardedNetworks.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
    {
        if (entry.Contains('/'))
        {
            options.KnownNetworks.Add(Microsoft.AspNetCore.HttpOverrides.IPNetwork.Parse(entry));
        }
        else if (IPAddress.TryParse(entry, out var address))
        {
            options.KnownProxies.Add(address);
        }
        else
        {
            throw new InvalidOperationException("FORWARDED_TRUSTED_NETWORKS must contain comma-separated IP addresses or CIDR networks.");
        }
    }
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Host.UsePlatformSerilog();
builder.Services.AddSharedInfrastructure(builder.Configuration);
builder.Services.TryAddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));
builder.Services.AddIdentityAccessInfrastructure(builder.Configuration);
builder.Services.AddAuthentication("Bearer")
    .AddScheme<AuthenticationSchemeOptions, JwtBearerHandler>("Bearer", _ => { });
builder.Services.AddPlatformAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login-by-ip", httpContext => RedisRateLimitPolicies.CreatePartition(httpContext, "login-by-ip"));
    options.AddPolicy("mercadopago-webhook", httpContext => RedisRateLimitPolicies.CreatePartition(httpContext, "mercadopago-webhook"));
    options.AddPolicy("assistant-by-ip", httpContext => RedisRateLimitPolicies.CreatePartition(httpContext, "assistant-by-ip"));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";
        context.HttpContext.Response.Headers.RetryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Ceiling(retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "60";
        await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Se excedió el límite de solicitudes."
        }, options: null, contentType: "application/problem+json", cancellationToken);
    };
});
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IAuthorizationHandler, AgencyScopeAuthorizationHandler>();
builder.Services.AddCompaniesAgenciesInfrastructure(builder.Configuration);
builder.Services.AddTransportSchedulingInfrastructure(builder.Configuration);
builder.Services.AddReservationsInfrastructure(builder.Configuration);
builder.Services.AddScoped<TransportPlatform.Modules.TransportScheduling.Application.Contracts.ITripSchedulingCoordinator, EfTripSchedulingCoordinator>();
builder.Services.AddScoped<EfTripFareRepricingCoordinator>();
builder.Services.AddScoped<TransportPlatform.Modules.TransportScheduling.Application.Contracts.ITripFareRepricingCoordinator>(sp => sp.GetRequiredService<EfTripFareRepricingCoordinator>());
builder.Services.AddScoped<TransportPlatform.Modules.TransportScheduling.Application.Contracts.IFareChangeCoordinator>(sp => sp.GetRequiredService<EfTripFareRepricingCoordinator>());
builder.Services.AddScoped<TransportPlatform.Shared.Contracts.Modules.ITripReservationGuard, EfTripReservationGuard>();
builder.Services.AddSalesPaymentsInfrastructure(builder.Configuration);
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.UseCases.CreateCounterSaleUseCase>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.UseCases.GetCounterDeparturesUseCase>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.UseCases.GetCounterSalesUseCase>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.Contracts.ICounterSaleTransactionCoordinator, CounterSaleTransactionCoordinator>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.Contracts.IOnlinePaymentTransactionCoordinator, OnlinePaymentTransactionCoordinator>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.Contracts.IOnlinePaymentApprovalCoordinator, OnlinePaymentApprovalCoordinator>();
builder.Services.AddScoped<TransportPlatform.Shared.Contracts.Administration.IStaffAccountsCoordinator, StaffAccountsCoordinator>();
builder.Services.AddScoped<TransportPlatform.Modules.IdentityAccess.Application.Contracts.IStaffAccountAgencyDirectory, StaffAgencyDirectory>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.Contracts.ICounterSaleTripReader, EfCounterSaleTripReader>();
builder.Services.AddScoped<TransportPlatform.Modules.SalesPayments.Application.Contracts.ICounterSalesReadRepository, EfCounterSalesReadRepository>();
builder.Services.AddQueriesReportsInfrastructure(builder.Configuration);
builder.Services.AddScoped<EfAgencyDashboardContracts>();
builder.Services.AddScoped<TransportPlatform.Shared.Contracts.Administration.IAgencyDashboardTripsApi>(sp => sp.GetRequiredService<EfAgencyDashboardContracts>());
builder.Services.AddScoped<TransportPlatform.Shared.Contracts.Administration.IAgencyDashboardReservationsApi>(sp => sp.GetRequiredService<EfAgencyDashboardContracts>());
builder.Services.AddScoped<TransportPlatform.Shared.Contracts.Administration.IAgencyDashboardSalesApi>(sp => sp.GetRequiredService<EfAgencyDashboardContracts>());
builder.Services.AddScoped<TransportPlatform.Modules.QueriesReports.Application.UseCases.GetAgencyDashboardUseCase>();
builder.Services.AddAuditNotificationsInfrastructure(builder.Configuration);
builder.Services.AddControllers()
    .AddApplicationPart(typeof(TransportPlatform.Modules.IdentityAccess.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.CompaniesAgencies.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.TransportScheduling.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.Reservations.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.SalesPayments.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.QueriesReports.Presentation.PresentationAssemblyMarker).Assembly)
    .AddApplicationPart(typeof(TransportPlatform.Modules.AuditNotifications.Presentation.PresentationAssemblyMarker).Assembly);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Token de acceso JWT"
    });
    options.OperationFilter<TransportPlatform.Host.AuthorizeCheckOperationFilter>();
    var documentedAssemblies = new[]
    {
        Assembly.GetExecutingAssembly(),
        typeof(TransportPlatform.Modules.QueriesReports.Presentation.PresentationAssemblyMarker).Assembly,
        typeof(TransportPlatform.Modules.Reservations.Presentation.PresentationAssemblyMarker).Assembly
        ,typeof(TransportPlatform.Modules.TransportScheduling.Presentation.PresentationAssemblyMarker).Assembly
        ,typeof(TransportPlatform.Modules.IdentityAccess.Presentation.PresentationAssemblyMarker).Assembly
        ,typeof(TransportPlatform.Modules.SalesPayments.Presentation.PresentationAssemblyMarker).Assembly
    };
    foreach (var assembly in documentedAssemblies)
    {
        var xmlPath = Path.ChangeExtension(assembly.Location, ".xml");
        if (File.Exists(xmlPath))
        {
            options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
        }
    }
});

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    await TransportPlatform.Host.DevelopmentDatabaseMigrator.ApplyAsync(app.Services);
}
app.UseForwardedHeaders();
app.UseMiddleware<InstanceIdentificationMiddleware>(exposeInstanceId);
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages(async statusCodeContext =>
{
    var httpContext = statusCodeContext.HttpContext;
    if (httpContext.Response.StatusCode is not (StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden))
        return;

    var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
    var problemDetails = new ProblemDetails
    {
        Status = httpContext.Response.StatusCode,
        Title = httpContext.Response.StatusCode == StatusCodes.Status401Unauthorized
            ? "Se requiere autenticación."
            : "Acceso denegado."
    };
    problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;
    await problemDetailsService.WriteAsync(new ProblemDetailsContext
    {
        HttpContext = httpContext,
        ProblemDetails = problemDetails
    });
});
app.UseRouting();
app.UseMiddleware<RedisRateLimitFailureMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<PersistedAccountAccessMiddleware>();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapControllers();
app.MapReservationsEndpoints();
app.MapGet("/health", GetHealth)
    .WithName("GetHealth")
    .WithSummary("Comprueba las dependencias y el despachador de notificaciones.")
    .WithDescription("Responde 200 si PostgreSQL, Redis, RabbitMQ y los workers requeridos están saludables o 503 si alguno no lo está; no revela credenciales ni detalles de conexión.")
    .Produces<object>(StatusCodes.Status200OK, "application/json")
    .Produces<object>(StatusCodes.Status503ServiceUnavailable, "application/json");

app.Run();

static async Task<IResult> GetHealth(HealthCheckService healthChecks, CancellationToken cancellationToken)
{
    var report = await healthChecks.CheckHealthAsync(cancellationToken);
    var statusCode = report.Status == HealthStatus.Healthy
        ? StatusCodes.Status200OK
        : StatusCodes.Status503ServiceUnavailable;
    var payload = new
    {
        status = report.Status.ToString().ToLowerInvariant(),
        components = report.Entries.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Status.ToString().ToLowerInvariant())
    };
    return Results.Json(payload, statusCode: statusCode);
}

/// <summary>Entry point assembly marker for ASP.NET Core integration tests.</summary>
public partial class Program { }
