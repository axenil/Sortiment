namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class AttributeOptionRow
{
    public Guid Id { get; set; }

    public Guid AttributeId { get; set; }

    public string Code { get; set; } = "";

    public int Position { get; set; }

    public string Labels { get; set; } = "{}";
}
