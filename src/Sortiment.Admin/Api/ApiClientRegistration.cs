using System.Net.Http.Headers;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace Sortiment.Admin.Api;

/// <summary>
/// Registers <see cref="SortimentApiClient"/>.
/// </summary>
internal static class ApiClientRegistration
{
    /// <summary>
    /// Adds <see cref="SortimentApiClient"/>, configured from <see cref="ApiOptions"/>. The admin does not start
    /// without an address and a key.
    /// </summary>
    /// <summary>
    /// Tunes the standard resilience of the admin's HTTP clients: an editor waits for every call, so a call that
    /// fails is retried once, quickly, and then reported instead of after half a minute.
    /// </summary>
    public static void ConfigureResilience(HttpStandardResilienceOptions options)
    {
        options.Retry.MaxRetryAttempts = 1;
        options.Retry.Delay = TimeSpan.FromMilliseconds(300);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
    }

    public static IServiceCollection AddSortimentApiClient(this IServiceCollection services)
    {
        services.AddOptions<ApiOptions>()
            .BindConfiguration(ApiOptions.Section)
            .Validate(
                options => options.BaseAddress is { IsAbsoluteUri: true },
                $"The address of the API is not configured. Set '{ApiOptions.Section}:BaseAddress' to an absolute URL, such as https://pim.example.com.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Key),
                $"The API key of the admin is not configured. Set '{ApiOptions.Section}:Key' in user secrets, or the environment variable 'Sortiment__Admin__Api__Key'.")
            .ValidateOnStart();

        services.AddHttpClient<SortimentApiClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<ApiOptions>>().Value;

            // Paths are relative, so an address with a path of its own needs to end with a slash to keep it.
            client.BaseAddress = new Uri(options.BaseAddress!.AbsoluteUri.TrimEnd('/') + "/");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Key);
        });

        return services;
    }
}
