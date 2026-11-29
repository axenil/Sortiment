namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class CategoryTreeRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public string Labels { get; set; } = "{}";

    public uint Version { get; set; }
}
