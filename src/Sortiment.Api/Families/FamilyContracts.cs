using Sortiment.Api.Http;
using Sortiment.Core.Families;

namespace Sortiment.Api.Families;

/// <summary>
/// A family: the attributes that a kind of product has, and which of them each channel requires.
/// </summary>
/// <param name="Id">The family's ID. It is read-only.</param>
/// <param name="Code">The family's code.</param>
/// <param name="Labels">The family's labels by locale tag.</param>
/// <param name="Attributes">The codes of the family's attributes, in order.</param>
/// <param name="Requirements">
/// The codes of the attributes each channel requires before a product is complete, by channel code. Channels without
/// requirements are left out.
/// </param>
internal sealed record FamilyResponse(
    Guid Id,
    string Code,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<string> Attributes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Requirements)
{
    public static FamilyResponse From(Family family, CodeBook codes) =>
        new(
            family.Id.Value,
            family.Code.Value,
            Http.Labels.ToResponse(family.Labels),
            codes.Attributes(family.Attributes),
            family.Requirements.Keys
                .Select(channel => (Channel: codes.Channel(channel), Required: family.RequiredAttributes(channel)))
                .Where(requirement => requirement.Required.Count > 0)
                .OrderBy(requirement => requirement.Channel, StringComparer.Ordinal)
                .ToDictionary(
                    requirement => requirement.Channel,
                    requirement => (IReadOnlyList<string>)codes.Attributes(requirement.Required),
                    StringComparer.Ordinal));
}

/// <summary>
/// Creates a family. Attributes and requirements are added afterwards.
/// </summary>
/// <param name="Code">The family's code, for example <c>t_shirts</c>.</param>
/// <param name="Labels">The family's labels by locale tag.</param>
internal sealed record CreateFamilyRequest(string? Code, IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Adds an attribute to the end of a family's attributes.
/// </summary>
/// <param name="Attribute">The attribute's code.</param>
internal sealed record AddFamilyAttributeRequest(string? Attribute);

/// <summary>
/// Sets the attributes a channel requires, replacing the ones it required before. An empty list removes the
/// channel's requirements.
/// </summary>
/// <param name="Attributes">The codes of the required attributes. Each must be one of the family's attributes.</param>
internal sealed record SetRequirementsRequest(IReadOnlyList<string?>? Attributes);

/// <summary>
/// A family variant: how the products of a family vary, by up to five axes such as color and size.
/// </summary>
/// <param name="Id">The family variant's ID. It is read-only.</param>
/// <param name="Code">The family variant's code.</param>
/// <param name="Family">The code of its family.</param>
/// <param name="Labels">The family variant's labels by locale tag.</param>
/// <param name="Axes">The codes of the axes, in order.</param>
/// <param name="VariantAttributes">
/// The codes of the attributes that are set per variant, axes included. The family's other attributes are set on the
/// product model.
/// </param>
internal sealed record FamilyVariantResponse(
    Guid Id,
    string Code,
    string Family,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<string> Axes,
    IReadOnlyList<string> VariantAttributes)
{
    public static FamilyVariantResponse From(FamilyVariant familyVariant, string family, CodeBook codes) =>
        new(
            familyVariant.Id.Value,
            familyVariant.Code.Value,
            family,
            Http.Labels.ToResponse(familyVariant.Labels),
            codes.Attributes(familyVariant.Axes),
            codes.Attributes(familyVariant.VariantAttributes));
}

/// <summary>
/// Creates a family variant. Its family and axes cannot change afterwards.
/// </summary>
/// <param name="Code">The family variant's code, for example <c>by_color_and_size</c>.</param>
/// <param name="Family">The code of the family whose products vary this way.</param>
/// <param name="Axes">The codes of the axes, in order: global single-select or boolean attributes of the family.</param>
/// <param name="VariantAttributes">The codes of the other attributes that are set per variant.</param>
/// <param name="Labels">The family variant's labels by locale tag.</param>
internal sealed record CreateFamilyVariantRequest(
    string? Code,
    string? Family,
    IReadOnlyList<string?>? Axes,
    IReadOnlyList<string?>? VariantAttributes = null,
    IReadOnlyDictionary<string, string?>? Labels = null);

/// <summary>
/// Makes an attribute of the family a variant attribute.
/// </summary>
/// <param name="Attribute">The attribute's code.</param>
internal sealed record AddVariantAttributeRequest(string? Attribute);
