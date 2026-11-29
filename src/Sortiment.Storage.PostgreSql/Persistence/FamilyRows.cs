namespace Sortiment.Storage.PostgreSql.Persistence;

internal sealed record FamilyRows(
    FamilyRow Family,
    List<FamilyAttributeRow> Attributes,
    List<FamilyRequirementRow> Requirements);
