namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class AttributeRow
{
    public Guid Id { get; set; }

    public string Code { get; set; } = "";

    public int Type { get; set; }

    public bool IsLocalizable { get; set; }

    public bool IsScopable { get; set; }

    /// <summary>
    /// The settings of the attribute's type as JSON, see <see cref="AttributeSettingsJson"/>.
    /// </summary>
    public string Settings { get; set; } = "{}";

    /// <summary>
    /// The asset family of an asset collection attribute, kept outside <see cref="Settings"/> so that the database
    /// can refuse to delete an asset family that attributes still use.
    /// </summary>
    public Guid? AssetFamilyId { get; set; }

    public string Labels { get; set; } = "{}";

    public uint Version { get; set; }
}
