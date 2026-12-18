using System.Globalization;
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

// The admin's own API key, so its requests can be told apart from other local clients in the API's logs.
var adminApiKey = builder.AddParameter(
    "admin-api-key",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// The password of the admin's local account, named "admin". It is generated and kept like the API key, and the admin
// only receives its hash (ADR 0023).
var adminPassword = builder.AddParameter(
    "admin-password",
    new GenerateParameterDefault { MinLength = 16, Special = false },
    secret: true,
    persist: true);

var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("sortiment");

var api = builder.AddProject<Projects.Sortiment_Api>("api")
    .WithReference(database)
    .WaitFor(database)
    .WithEnvironment("Sortiment__Api__MigrateOnStartup", "true")
    .WithEnvironment("Sortiment__Api__Keys__0__Name", "local")
    .WithEnvironment(async context =>
    {
        var key = await apiKey.Resource.GetValueAsync(context.CancellationToken) ?? string.Empty;
        context.EnvironmentVariables["Sortiment__Api__Keys__0__Hash"] = hashKey(key);
    })
    .WithEnvironment("Sortiment__Api__Keys__1__Name", "admin")
    .WithEnvironment(async context =>
    {
        var key = await adminApiKey.Resource.GetValueAsync(context.CancellationToken) ?? string.Empty;
        context.EnvironmentVariables["Sortiment__Api__Keys__1__Hash"] = hashKey(key);
    });

builder.AddProject<Projects.Sortiment_Admin>("admin")
    .WithReference(api)
    .WaitFor(api)
    .WithEnvironment("Sortiment__Admin__Api__BaseAddress", "https+http://api")
    .WithEnvironment("Sortiment__Admin__Api__Key", adminApiKey)
    .WithEnvironment("Sortiment__Admin__Accounts__0__Name", "admin")
    .WithEnvironment(async context =>
    {
        var password = await adminPassword.Resource.GetValueAsync(context.CancellationToken) ?? string.Empty;
        context.EnvironmentVariables["Sortiment__Admin__Accounts__0__PasswordHash"] = hashPassword(password);
    });

await builder.Build().RunAsync();

// The API stores only the SHA-256 hash of a key (ADR 0022).
static string hashKey(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

// The same format as the admin's own hashes, which its 'hash-password' command makes: PBKDF2 with SHA-256,
// 600 000 iterations and a random salt.
static string hashPassword(string password)
{
    const int iterations = 600_000;
    var salt = RandomNumberGenerator.GetBytes(16);
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
    return string.Join(
        '$',
        "pbkdf2-sha256",
        iterations.ToString(CultureInfo.InvariantCulture),
        Convert.ToBase64String(salt),
        Convert.ToBase64String(hash));
}
