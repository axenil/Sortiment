using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Sortiment.Api.Attributes;
using Sortiment.Api.Categories;
using Sortiment.Api.Channels;
using Sortiment.Api.Families;
using Sortiment.Api.Hosting;
using Sortiment.Api.Http;
using Sortiment.Api.Products;
using Sortiment.ServiceDefaults;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api;

/// <summary>
/// Builds and starts the API (ADR 0022).
/// </summary>
internal static class SortimentApi
{
    /// <summary>
    /// The name of the connection string of the catalog database, as Aspire passes it.
    /// </summary>
    public const string ConnectionStringName = "sortiment";

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServiceDefaults();

        builder.Services.AddOptions<SortimentApiOptions>()
            .BindConfiguration(SortimentApiOptions.Section)
            .Validate(
                options => options.Keys.All(key => !string.IsNullOrWhiteSpace(key.Name) && ApiKeyAuthentication.IsValidHash(key.Hash)),
                "Every API key needs a name and a hash of 64 hexadecimal digits.")
            .ValidateOnStart();
        builder.Services.AddSortimentPostgreSql(options =>
            options.ConnectionString = builder.Configuration.GetConnectionString(ConnectionStringName) ?? string.Empty);

        // Without a database the API cannot serve anything, so it refuses to start instead of failing every request.
        builder.Services.AddOptions<SortimentPostgreSqlOptions>()
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                $"The connection string 'ConnectionStrings:{ConnectionStringName}' is not configured. Set it in user secrets, or in the environment variable 'ConnectionStrings__{ConnectionStringName}'.")
            .ValidateOnStart();
        builder.Services.AddScoped<ChannelService>();
        builder.Services.AddScoped<AttributeService>();
        builder.Services.AddScoped<FamilyService>();
        builder.Services.AddScoped<FamilyVariantService>();
        builder.Services.AddScoped<CategoryTreeService>();
        builder.Services.AddScoped<ProductService>();
        builder.Services.AddScoped<ProductModelService>();

        builder.Services.AddAuthentication(ApiKeyAuthentication.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthentication>(ApiKeyAuthentication.SchemeName, configureOptions: null);
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        builder.Services.Configure<JsonOptions>(options =>
        {
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            options.SerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        });

        // A request that cannot be read becomes a 400 problem in every environment, never an exception.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            if (!problem.Extensions.ContainsKey(ApiProblems.ErrorsKey))
            {
                var status = problem.Status ?? StatusCodes.Status500InternalServerError;
                problem.Extensions[ApiProblems.ErrorsKey] = new[]
                {
                    new ApiError(ApiProblems.CodeOf(status), ApiProblems.MessageOf(status), new Dictionary<string, string>()),
                };
            }
        });

        builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[ApiKeyAuthentication.SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "An API key, sent as a bearer token.",
            };
            document.Security =
            [
                new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(ApiKeyAuthentication.SchemeName, document)] = [] },
            ];
            return Task.CompletedTask;
        }));

        var app = builder.Build();

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi().AllowAnonymous();
        app.MapScalarApiReference(options => options
                .WithTitle("Sortiment API")
                .AddPreferredSecuritySchemes(ApiKeyAuthentication.SchemeName))
            .AllowAnonymous();
        app.MapDefaultEndpoints();
        var api = app.MapGroup("/api/v1");
        api.MapChannels();
        api.MapAttributes();
        api.MapFamilies();
        api.MapFamilyVariants();
        api.MapCategoryTrees();
        api.MapProducts();
        api.MapProductModels();

        return app;
    }

    /// <summary>
    /// Prepares the storage before the API takes requests: applies the migrations if
    /// <see cref="SortimentApiOptions.MigrateOnStartup"/> is set. It also warns if no API key is configured, because
    /// every request would then be refused.
    /// </summary>
    public static async Task PrepareAsync(WebApplication app, CancellationToken cancellationToken)
    {
        var options = app.Services.GetRequiredService<IOptions<SortimentApiOptions>>().Value;
        if (options.Keys.Count == 0)
        {
            Log.NoApiKeys(app.Logger, SortimentApiOptions.Section);
        }

        if (!options.MigrateOnStartup)
        {
            return;
        }

        try
        {
            await app.Services.MigrateSortimentDatabaseAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.MigrationFailed(app.Logger, exception, ConnectionStringName);
            throw;
        }
    }
}

/// <summary>
/// The log messages of the API's startup.
/// </summary>
internal static partial class Log
{
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No API key is configured under '{Section}:Keys', so every request except the health checks will be refused with 401.")]
    public static partial void NoApiKeys(ILogger logger, string section);

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "The database migrations could not be applied. Check that PostgreSQL is running and reachable, and that the connection string 'ConnectionStrings:{Name}' is correct.")]
    public static partial void MigrationFailed(ILogger logger, Exception exception, string name);
}
