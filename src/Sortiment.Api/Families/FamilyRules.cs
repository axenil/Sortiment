using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Families;

namespace Sortiment.Api.Families;

/// <summary>
/// The errors of rules that span families and family variants, which the application services check (ADR 0015).
/// </summary>
internal static class FamilyRules
{
    public static ResultError AttributeIsAxis(FamilyCode family, AttributeCode attribute, FamilyVariantCode familyVariant) =>
        new ResultError(
                "family.attribute_is_axis",
                $"Attribute '{attribute}' cannot be removed from family '{family}' because it is an axis of family variant '{familyVariant}'.")
            .WithContext(ErrorContextKeys.Family, family.Value)
            .WithContext(ErrorContextKeys.Attribute, attribute.Value)
            .WithContext(ErrorContextKeys.FamilyVariant, familyVariant.Value);
}
