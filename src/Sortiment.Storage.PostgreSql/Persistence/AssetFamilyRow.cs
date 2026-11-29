namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class AssetFamilyRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public List<string> AllowedMediaTypes { get; set; } = [];

    public long? MaxFileSize { get; set; }

    public string Labels { get; set; } = "{}";

    public uint Version { get; set; }
}
