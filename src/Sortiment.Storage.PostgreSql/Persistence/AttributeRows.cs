namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed record AttributeRows(AttributeRow Attribute, List<AttributeOptionRow> Options);
