using Sortiment.Core;
using Sortiment.Core.Attributes;

namespace Sortiment.Api.Attributes;

/// <summary>
/// The errors of rules that span attributes and the values of products and product models, which the application
/// services check.
/// </summary>
internal static class AttributeRules
{
    public static ResultError OptionInUse(AttributeCode attribute, AttributeOptionCode option) =>
        new ResultError(
                "attribute.option_in_use",
                $"Option '{option}' cannot be removed from attribute '{attribute}' because products or product models select it.")
            .WithContext(ErrorContextKeys.Attribute, attribute.Value)
            .WithContext(ErrorContextKeys.Option, option.Value);
}
