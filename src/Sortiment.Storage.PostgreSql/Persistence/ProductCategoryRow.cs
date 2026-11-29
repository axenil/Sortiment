namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class ProductCategoryRow
{
    public Guid ProductId { get; set; }

    public Guid CategoryId { get; set; }

    public int Position { get; set; }
}
