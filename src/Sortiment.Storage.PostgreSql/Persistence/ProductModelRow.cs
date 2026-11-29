namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class ProductModelRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public Guid FamilyVariantId { get; set; }

    /// <summary>
    /// The values as JSON, see <see cref="StoredValue"/>.
    /// </summary>
    public string Values { get; set; } = "[]";

    public uint Version { get; set; }
}
