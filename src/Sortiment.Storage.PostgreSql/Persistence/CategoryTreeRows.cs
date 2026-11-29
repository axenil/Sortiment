namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed record CategoryTreeRows(CategoryTreeRow Tree, List<CategoryRow> Categories);
