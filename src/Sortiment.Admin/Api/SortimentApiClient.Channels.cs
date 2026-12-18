namespace Sortiment.Admin.Api;

/// <summary>
/// A channel: a destination for product data, such as a web shop, with the locales it publishes.
/// </summary>
/// <param name="Id">The channel's ID.</param>
/// <param name="Code">The channel's code.</param>
/// <param name="Locales">The locale tags the channel publishes, in the order they were added.</param>
/// <param name="Labels">The channel's labels by locale tag.</param>
public sealed record Channel(
    Guid Id,
    string Code,
    IReadOnlyList<string> Locales,
    IReadOnlyDictionary<string, string> Labels);

/// <summary>
/// Creates a channel.
/// </summary>
/// <param name="Code">The channel's code.</param>
/// <param name="Locales">The locale tags the channel publishes, at least one.</param>
/// <param name="Labels">The channel's labels by locale tag.</param>
public sealed record NewChannel(
    string Code,
    IReadOnlyList<string> Locales,
    IReadOnlyDictionary<string, string>? Labels = null);

public sealed partial class SortimentApiClient
{
    private const string Channels = "channels";

    /// <summary>
    /// Lists channels by code, a page at a time.
    /// </summary>
    public Task<ApiResult<Page<Channel>>> ListChannelsAsync(
        string? after = null,
        int? limit = null,
        CancellationToken cancellationToken = default) =>
        GetAsync<Page<Channel>>(WithQuery(PathOf(Channels), ("after", after), ("limit", limit?.ToString(System.Globalization.CultureInfo.InvariantCulture))), cancellationToken);

    /// <summary>
    /// Lists every channel by code, reading one page after another.
    /// </summary>
    public async Task<ApiResult<IReadOnlyList<Channel>>> ListAllChannelsAsync(CancellationToken cancellationToken = default)
    {
        var channels = new List<Channel>();
        string? after = null;
        do
        {
            var page = await ListChannelsAsync(after, MaxPageSize, cancellationToken);
            if (!page.IsSuccess)
            {
                return ApiResult.Failure<IReadOnlyList<Channel>>(page.Status, page.Errors);
            }

            channels.AddRange(page.Value.Items);
            after = page.Value.Next;
        }
        while (after is not null);

        return ApiResult.Success<IReadOnlyList<Channel>>(200, channels);
    }

    /// <summary>
    /// Gets a channel.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> GetChannelAsync(string code, CancellationToken cancellationToken = default) =>
        GetVersionedAsync<Channel>(PathOf(Channels, code), cancellationToken);

    /// <summary>
    /// Creates a channel.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> CreateChannelAsync(NewChannel channel, CancellationToken cancellationToken = default) =>
        ChangeAsync<Channel>(HttpMethod.Post, PathOf(Channels), channel, ifMatch: null, cancellationToken);

    /// <summary>
    /// Deletes a channel, unless it has changed since it was read.
    /// </summary>
    public Task<ApiResult<Done>> DeleteChannelAsync(Versioned<Channel> channel, CancellationToken cancellationToken = default) =>
        DeleteAsync(PathOf(Channels, channel.Value.Code), channel.ETag, cancellationToken);

    /// <summary>
    /// Adds a locale to a channel.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> AddChannelLocaleAsync(
        Versioned<Channel> channel,
        string locale,
        CancellationToken cancellationToken = default) =>
        ChangeAsync<Channel>(HttpMethod.Post, PathOf(Channels, channel.Value.Code, "locales"), new { locale }, channel.ETag, cancellationToken);

    /// <summary>
    /// Removes a locale from a channel.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> RemoveChannelLocaleAsync(
        Versioned<Channel> channel,
        string locale,
        CancellationToken cancellationToken = default) =>
        ChangeAsync<Channel>(HttpMethod.Delete, PathOf(Channels, channel.Value.Code, "locales", locale), body: null, channel.ETag, cancellationToken);

    /// <summary>
    /// Sets a channel's label in a locale.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> SetChannelLabelAsync(
        Versioned<Channel> channel,
        string locale,
        string text,
        CancellationToken cancellationToken = default) =>
        ChangeAsync<Channel>(HttpMethod.Put, PathOf(Channels, channel.Value.Code, "labels", locale), new { text }, channel.ETag, cancellationToken);

    /// <summary>
    /// Removes a channel's label in a locale.
    /// </summary>
    public Task<ApiResult<Versioned<Channel>>> RemoveChannelLabelAsync(
        Versioned<Channel> channel,
        string locale,
        CancellationToken cancellationToken = default) =>
        ChangeAsync<Channel>(HttpMethod.Delete, PathOf(Channels, channel.Value.Code, "labels", locale), body: null, channel.ETag, cancellationToken);
}
