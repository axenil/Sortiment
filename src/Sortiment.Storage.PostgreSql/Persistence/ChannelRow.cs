namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class ChannelRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public List<string> Locales { get; set; } = [];

    public string Labels { get; set; } = "{}";

    public uint Version { get; set; }
}
