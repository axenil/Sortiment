namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class ProductModelCategoryRow
{
    public Guid ProductModelId { get; set; }

    public Guid CategoryId { get; set; }

    public int Position { get; set; }
}
