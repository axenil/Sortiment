namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class FamilyVariantRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public Guid FamilyId { get; set; }

    public List<Guid> Axes { get; set; } = [];

    public List<Guid> VariantAttributes { get; set; } = [];

    public string Labels { get; set; } = "{}";

    public uint Version { get; set; }
}
