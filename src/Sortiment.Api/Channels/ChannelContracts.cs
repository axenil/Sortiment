using Sortiment.Core.Channels;

namespace Sortiment.Api.Channels;

/// <summary>
/// A channel: a destination for product data, such as a web shop, with the locales it publishes.
/// </summary>
/// <param name="Id">The channel's ID. It is read-only.</param>
/// <param name="Code">The channel's code.</param>
/// <param name="Locales">The locales the channel publishes, in the order they were added.</param>
/// <param name="Labels">The channel's labels by locale tag.</param>
internal sealed record ChannelResponse(
    Guid Id,
    string Code,
    IReadOnlyList<string> Locales,
    IReadOnlyDictionary<string, string> Labels)
{
    public static ChannelResponse From(Channel channel) =>
        new(
            channel.Id.Value,
            channel.Code.Value,
            channel.Locales.Select(locale => locale.Code).ToList(),
            Http.Labels.ToResponse(channel.Labels));
}

/// <summary>
/// Creates a channel.
/// </summary>
/// <param name="Code">The channel's code, for example <c>ecommerce</c>.</param>
/// <param name="Locales">The locales the channel publishes, at least one, for example <c>sv-SE</c>.</param>
/// <param name="Labels">The channel's labels by locale tag.</param>
internal sealed record CreateChannelRequest(
    string? Code,
    IReadOnlyList<string?>? Locales,
    IReadOnlyDictionary<string, string?>? Labels);

/// <summary>
/// Adds a locale to a channel.
/// </summary>
/// <param name="Locale">The locale tag, for example <c>en-GB</c>.</param>
internal sealed record AddLocaleRequest(string? Locale);
