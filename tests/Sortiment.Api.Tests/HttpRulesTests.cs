using Sortiment.Api.Http;

namespace Sortiment.Api.Tests;

public sealed class HttpRulesTests
{
    [Theory]
    [InlineData("request.malformed", 400)]
    [InlineData("code.invalid_characters", 400)]
    [InlineData("locale.invalid_format", 400)]
    [InlineData("sku.too_long", 400)]
    [InlineData("request.not_found", 404)]
    [InlineData("attribute.option_not_found", 404)]
    [InlineData("storage.code_taken", 409)]
    [InlineData("product_target.sku_taken", 409)]
    [InlineData("storage.in_use", 409)]
    [InlineData("attribute.option_in_use", 409)]
    [InlineData("product.axis_combination_taken", 409)]
    [InlineData("storage.conflict", 409)]
    [InlineData("product_target.conflict", 409)]
    [InlineData("request.precondition_failed", 412)]
    [InlineData("request.precondition_required", 428)]
    [InlineData("channel.locale_required", 422)]
    [InlineData("label.too_long", 422)]
    [InlineData("request.setting_not_supported", 422)]
    [InlineData("request.value_not_supported", 422)]
    public void ErrorCodesMapToStatusesAsInTheDesign(string code, int status) =>
        ApiProblems.StatusOf(code).ShouldBe(status);

    [Theory]
    [InlineData("\"7\"", true)]
    [InlineData("*", true)]
    [InlineData("\"3\", \"7\"", true)]
    [InlineData("\"3\"", false)]
    [InlineData("W/\"7\"", false)]
    [InlineData("7", false)]
    public void IfMatchMustNameTheCurrentVersion(string ifMatch, bool matches) =>
        EntityTags.Check(ifMatch, 7, "channel", "ecommerce").IsSuccess.ShouldBe(matches);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void AMissingIfMatchIsReported(string? ifMatch) =>
        EntityTags.Check(ifMatch, 7, "channel", "ecommerce").Errors.ShouldHaveSingleItem().Code
            .ShouldBe("request.precondition_required");
}
