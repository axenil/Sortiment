namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class FamilyAttributeRow
{
    public Guid FamilyId { get; set; }

    public Guid AttributeId { get; set; }

    public int Position { get; set; }
}
