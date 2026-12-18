using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Sortiment.ServiceDefaults;

/// <summary>
/// The defaults that every Sortiment host shares: health checks, OpenTelemetry, service discovery and resilient HTTP
/// clients.
/// </summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>
    /// The path of the readiness check: every health check must pass.
    /// </summary>
    public const string HealthPath = "/health";

    /// <summary>
    /// The path of the liveness check: only the checks tagged <c>live</c> must pass.
    /// </summary>
    public const string AlivePath = "/alive";

    private const string LiveTag = "live";

    /// <summary>
    /// Adds the shared defaults to a host.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the host builder.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="configureResilience">
    /// Changes the standard resilience of the host's HTTP clients, for example to fail faster in a host that a person
    /// waits for. Retries of unsafe methods stay off.
    /// </param>
    /// <returns>The host builder.</returns>
    public static TBuilder AddServiceDefaults<TBuilder>(
        this TBuilder builder,
        Action<HttpStandardResilienceOptions>? configureResilience = null)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ConfigureOpenTelemetry();
        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), [LiveTag]);
        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Only safe requests are retried: a repeated POST could create something twice.
            http.AddStandardResilienceHandler(options =>
            {
                configureResilience?.Invoke(options);
                options.Retry.DisableForUnsafeHttpMethods();
            });
            http.AddServiceDiscovery();
        });

        return builder;
    }

    /// <summary>
    /// Maps the health check endpoints, <see cref="HealthPath"/> and <see cref="AlivePath"/>. They need no
    /// authentication and report only whether the host is healthy.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The application.</returns>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks(HealthPath).AllowAnonymous();
        app.MapHealthChecks(AlivePath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(LiveTag) })
            .AllowAnonymous();

        return app;
    }

    private static void ConfigureOpenTelemetry<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context =>
                        !context.Request.Path.StartsWithSegments(HealthPath, StringComparison.OrdinalIgnoreCase)
                        && !context.Request.Path.StartsWithSegments(AlivePath, StringComparison.OrdinalIgnoreCase))
                .AddHttpClientInstrumentation());

        // Telemetry is exported only when an endpoint is configured, as Aspire does for the projects it starts.
        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }
    }
}
