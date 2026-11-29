namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class CategoryRow
{
    public Guid Id { get; set; }

    public Guid TreeId { get; set; }

    public string Code { get; set; } = "";

    public Guid? ParentId { get; set; }

    /// <summary>
    /// The category's position among its siblings, starting at 0.
    /// </summary>
    public int Position { get; set; }

    public string Labels { get; set; } = "{}";
}
