using System.Security.Cryptography;
using System.Text;

var builder = DistributedApplication.CreateBuilder(args);

// The API key of local clients. It is generated once and kept in the AppHost's user secrets; the API only receives
// its hash (ADR 0022).
var apiKey = builder.AddParameter(
    "api-key",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("sortiment");

builder.AddProject<Projects.Sortiment_Api>("api")
    .WithReference(database)
    .WaitFor(database)
    .WithEnvironment("Sortiment__Api__MigrateOnStartup", "true")
    .WithEnvironment("Sortiment__Api__Keys__0__Name", "local")
    .WithEnvironment(async context =>
    {
        var key = await apiKey.Resource.GetValueAsync(context.CancellationToken) ?? string.Empty;
        context.EnvironmentVariables["Sortiment__Api__Keys__0__Hash"] =
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    });

await builder.Build().RunAsync();
