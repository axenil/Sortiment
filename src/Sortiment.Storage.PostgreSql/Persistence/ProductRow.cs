namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class ProductRow
{
    public Guid Id { get; set; }

    /// <summary>
    /// The SKU as it was entered.
    /// </summary>
    public string Sku { get; set; } = "";

    /// <summary>
    /// The SKU in invariant upper case, which compares the way <c>Sku</c> does. Its unique constraint keeps SKUs that
    /// differ only in casing apart.
    /// </summary>
    public string SkuKey { get; set; } = "";

    public Guid FamilyId { get; set; }

    public Guid? ProductModelId { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary>
    /// The values as JSON, see <see cref="StoredValue"/>.
    /// </summary>
    public string Values { get; set; } = "[]";

    public uint Version { get; set; }
}
