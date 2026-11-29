using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Files;
using Sortiment.Core.Measurements;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// Turns definitions into rows from their public state, and rows back into definitions with <c>Restore</c>
/// (ADR 0011, ADR 0021).
/// </summary>
/// <remarks>
/// Stored data that a <c>Restore</c> method or a settings setter rejects is corrupt, which is an infrastructure
/// failure, so it throws.
/// </remarks>
internal static class DefinitionMapper
{
    public static ChannelRow ToRow(Channel channel) => new()
    {
        Id = channel.Id.Value,
        Code = channel.Code.Value,
        Locales = channel.Locales.Select(locale => locale.Code).ToList(),
        Labels = JsonColumns.WriteLabels(channel.Labels),
    };

    public static Channel ToChannel(ChannelRow row) =>
        Channel.Restore(
            new ChannelId(row.Id),
            ChannelCode.Parse(row.Code),
            row.Locales.Select(Locale.Parse),
            JsonColumns.ReadLabels(row.Labels));

    public static AttributeRows ToRows(AttributeDefinition attribute)
    {
        var row = new AttributeRow
        {
            Id = attribute.Id.Value,
            Code = attribute.Code.Value,
            Type = (int)attribute.Type,
            IsLocalizable = attribute.IsLocalizable,
            IsScopable = attribute.IsScopable,
            Labels = JsonColumns.WriteLabels(attribute.Labels),
        };
        var options = new List<AttributeOptionRow>();
        AttributeSettingsJson settings;
        switch (attribute.Settings)
        {
            case TextSettings text:
                settings = new AttributeSettingsJson { MaxLength = text.MaxLength };
                break;
            case NumberSettings number:
                settings = new AttributeSettingsJson
                {
                    MinValue = number.MinValue,
                    MaxValue = number.MaxValue,
                    DecimalPlaces = number.DecimalPlaces,
                };
                break;
            case MeasurementSettings measurement:
                settings = new AttributeSettingsJson { MeasurementFamilyId = measurement.Family.Id.Value };
                break;
            case AssetCollectionSettings assets:
                settings = new AttributeSettingsJson { MaxCount = assets.MaxCount };
                row.AssetFamilyId = assets.AssetFamilyId.Value;
                break;
            case SelectSettings select:
                settings = new AttributeSettingsJson();
                options.AddRange(select.Options.Select((option, position) => new AttributeOptionRow
                {
                    Id = option.Id.Value,
                    AttributeId = attribute.Id.Value,
                    Code = option.Code.Value,
                    Position = position,
                    Labels = JsonColumns.WriteLabels(option.Labels),
                }));
                break;
            default:
                settings = new AttributeSettingsJson();
                break;
        }

        row.Settings = JsonColumns.Write(settings);
        return new AttributeRows(row, options);
    }

    public static AttributeDefinition ToAttribute(AttributeRow row, IEnumerable<AttributeOptionRow> options)
    {
        var id = new AttributeId(row.Id);
        var code = AttributeCode.Parse(row.Code);
        var type = (AttributeType)row.Type;
        var labels = JsonColumns.ReadLabels(row.Labels);
        var settings = JsonColumns.Read<AttributeSettingsJson>(row.Settings);
        var attribute = type switch
        {
            AttributeType.Measurement => AttributeDefinition.RestoreMeasurement(
                id,
                code,
                MeasurementFamilies.Find(new MeasurementFamilyId(
                    settings.MeasurementFamilyId ?? throw Corrupt(code, "it has no measurement family")))
                ?? throw Corrupt(code, $"its measurement family {settings.MeasurementFamilyId} does not exist"),
                row.IsLocalizable,
                row.IsScopable,
                labels),
            AttributeType.AssetCollection => AttributeDefinition.RestoreAssetCollection(
                id,
                code,
                new AssetFamilyId(row.AssetFamilyId ?? throw Corrupt(code, "it has no asset family")),
                row.IsLocalizable,
                row.IsScopable,
                labels),
            _ => AttributeDefinition.Restore(id, code, type, row.IsLocalizable, row.IsScopable, labels),
        };

        switch (attribute.Settings)
        {
            case TextSettings text:
                Check(code, text.SetMaxLength(settings.MaxLength));
                break;
            case NumberSettings number:
                Check(code, number.SetRange(settings.MinValue, settings.MaxValue));
                Check(code, number.SetDecimalPlaces(settings.DecimalPlaces));
                break;
            case AssetCollectionSettings assets:
                Check(code, assets.SetMaxCount(settings.MaxCount));
                break;
            case SelectSettings select:
                foreach (var option in options.OrderBy(option => option.Position))
                {
                    select.RestoreOption(
                        new AttributeOptionId(option.Id),
                        AttributeOptionCode.Parse(option.Code),
                        JsonColumns.ReadLabels(option.Labels));
                }

                break;
        }

        return attribute;
    }

    public static FamilyRows ToRows(Family family) =>
        new(
            new FamilyRow
            {
                Id = family.Id.Value,
                Code = family.Code.Value,
                Labels = JsonColumns.WriteLabels(family.Labels),
            },
            family.Attributes
                .Select((attribute, position) => new FamilyAttributeRow
                {
                    FamilyId = family.Id.Value,
                    AttributeId = attribute.Value,
                    Position = position,
                })
                .ToList(),
            family.Requirements
                .SelectMany(requirement => requirement.Value.Select(attribute => new FamilyRequirementRow
                {
                    FamilyId = family.Id.Value,
                    ChannelId = requirement.Key.Value,
                    AttributeId = attribute.Value,
                }))
                .ToList());

    public static Family ToFamily(
        FamilyRow row,
        IEnumerable<FamilyAttributeRow> attributes,
        IEnumerable<FamilyRequirementRow> requirements) =>
        Family.Restore(
            new FamilyId(row.Id),
            FamilyCode.Parse(row.Code),
            attributes.OrderBy(attribute => attribute.Position).Select(attribute => new AttributeId(attribute.AttributeId)),
            requirements
                .GroupBy(requirement => requirement.ChannelId)
                .ToDictionary(
                    group => new ChannelId(group.Key),
                    group => (IReadOnlySet<AttributeId>)group
                        .Select(requirement => new AttributeId(requirement.AttributeId))
                        .ToHashSet()),
            JsonColumns.ReadLabels(row.Labels));

    public static FamilyVariantRow ToRow(FamilyVariant familyVariant) => new()
    {
        Id = familyVariant.Id.Value,
        Code = familyVariant.Code.Value,
        FamilyId = familyVariant.FamilyId.Value,
        Axes = familyVariant.Axes.Select(axis => axis.Value).ToList(),
        VariantAttributes = familyVariant.VariantAttributes.Select(attribute => attribute.Value).ToList(),
        Labels = JsonColumns.WriteLabels(familyVariant.Labels),
    };

    public static FamilyVariant ToFamilyVariant(FamilyVariantRow row) =>
        FamilyVariant.Restore(
            new FamilyVariantId(row.Id),
            FamilyVariantCode.Parse(row.Code),
            new FamilyId(row.FamilyId),
            row.Axes.Select(axis => new AttributeId(axis)),
            row.VariantAttributes.Select(attribute => new AttributeId(attribute)),
            JsonColumns.ReadLabels(row.Labels));

    public static CategoryTreeRows ToRows(CategoryTree tree) =>
        new(
            new CategoryTreeRow
            {
                Id = tree.Id.Value,
                Code = tree.Code.Value,
                Labels = JsonColumns.WriteLabels(tree.Labels),
            },
            tree.Categories
                .Select(category => new CategoryRow
                {
                    Id = category.Id.Value,
                    TreeId = tree.Id.Value,
                    Code = category.Code.Value,
                    ParentId = category.ParentId?.Value,
                    Position = tree.Children(category.ParentId).ToList().IndexOf(category),
                    Labels = JsonColumns.WriteLabels(category.Labels),
                })
                .ToList());

    public static CategoryTree ToCategoryTree(CategoryTreeRow row, IEnumerable<CategoryRow> categories) =>
        CategoryTree.Restore(
            new CategoryTreeId(row.Id),
            CategoryTreeCode.Parse(row.Code),
            categories
                .OrderBy(category => category.Position)
                .Select(category => new Category(
                    new CategoryId(category.Id),
                    CategoryCode.Parse(category.Code),
                    category.ParentId is { } parent ? new CategoryId(parent) : null,
                    JsonColumns.ReadLabels(category.Labels))),
            JsonColumns.ReadLabels(row.Labels));

    public static AssetFamilyRow ToRow(AssetFamily family) => new()
    {
        Id = family.Id.Value,
        Code = family.Code.Value,
        AllowedMediaTypes = family.AllowedMediaTypes.Select(pattern => pattern.ToString()).ToList(),
        MaxFileSize = family.MaxFileSize,
        Labels = JsonColumns.WriteLabels(family.Labels),
    };

    public static AssetFamily ToAssetFamily(AssetFamilyRow row) =>
        AssetFamily.Restore(
            new AssetFamilyId(row.Id),
            AssetFamilyCode.Parse(row.Code),
            row.AllowedMediaTypes.Select(MediaTypePattern.Parse),
            row.MaxFileSize,
            JsonColumns.ReadLabels(row.Labels));

    private static void Check(AttributeCode attribute, Result result)
    {
        if (result.IsFailure)
        {
            throw Corrupt(attribute, string.Join(" ", result.Errors.Select(error => error.Message)));
        }
    }

    private static InvalidOperationException Corrupt(AttributeCode attribute, string problem) =>
        new($"The stored attribute '{attribute}' cannot be loaded: {problem}");
}
