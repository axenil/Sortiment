namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed class FamilyRequirementRow
{
    public Guid FamilyId { get; set; }

    public Guid ChannelId { get; set; }

    public Guid AttributeId { get; set; }
}
