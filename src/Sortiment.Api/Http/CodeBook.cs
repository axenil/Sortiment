using Sortiment.Core.Attributes;
using Sortiment.Core.Channels;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Http;

/// <summary>
/// The codes of the attributes and channels of a catalog, by ID, for responses that refer to them. Responses name
/// references by code; IDs stay inside (ADR 0022).
/// </summary>
internal sealed class CodeBook
{
    private readonly Dictionary<AttributeId, string> _attributes;
    private readonly Dictionary<ChannelId, string> _channels;

    private CodeBook(Dictionary<AttributeId, string> attributes, Dictionary<ChannelId, string> channels)
    {
        _attributes = attributes;
        _channels = channels;
    }

    public static async Task<CodeBook> LoadAsync(SortimentStore store, CancellationToken cancellationToken)
    {
        var attributes = await store.ListAttributesAsync(cancellationToken);
        var channels = await store.ListChannelsAsync(cancellationToken);
        return new CodeBook(
            attributes.ToDictionary(attribute => attribute.Id, attribute => attribute.Code.Value),
            channels.ToDictionary(channel => channel.Id, channel => channel.Code.Value));
    }

    /// <summary>
    /// Gets an attribute's code. Stored references always resolve, because storage refuses to delete what others use.
    /// </summary>
    public string Attribute(AttributeId id) => _attributes.GetValueOrDefault(id) ?? id.ToString();

    public string Channel(ChannelId id) => _channels.GetValueOrDefault(id) ?? id.ToString();

    public List<string> Attributes(IEnumerable<AttributeId> ids) => ids.Select(Attribute).ToList();
}
