using Sortiment.Core;

namespace Sortiment.Storage.PostgreSql;

/// <summary>
/// A kind of definition, for error messages and context.
/// </summary>
/// <param name="Name">The kind in lowercase words, for example "family variant".</param>
/// <param name="ContextKey">The <see cref="ErrorContextKeys"/> key that holds a definition's code.</param>
internal sealed record DefinitionKind(string Name, string ContextKey)
{
    public static DefinitionKind Channel { get; } = new("channel", ErrorContextKeys.Channel);

    public static DefinitionKind Attribute { get; } = new("attribute", ErrorContextKeys.Attribute);

    public static DefinitionKind Family { get; } = new("family", ErrorContextKeys.Family);

    public static DefinitionKind FamilyVariant { get; } = new("family variant", ErrorContextKeys.FamilyVariant);

    public static DefinitionKind CategoryTree { get; } = new("category tree", ErrorContextKeys.CategoryTree);

    public static DefinitionKind AssetFamily { get; } = new("asset family", ErrorContextKeys.AssetFamily);

    public string Capitalized => char.ToUpperInvariant(Name[0]) + Name[1..];
}
