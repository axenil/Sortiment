using Sortiment.Admin.Api;
using Sortiment.Admin.Components.Forms;

namespace Sortiment.Admin.Tests;

public sealed class ProblemsTests
{
    private static readonly Problems Some = Problems.Of(ApiResult.Failure<Done>(
        400,
        [
            Error("code.invalid", "The code is invalid.", "code"),
            Error("locale.invalid", "The second locale is invalid.", "locales[1]"),
            Error("locale.invalid", "The third locale is invalid.", "locales[2]"),
            Error("label.too_long", "The label is too long.", "labels.sv-SE"),
            Error("channel.in_use", "The channel is in use.", null),
            Error("code.other", "A field that starts like another.", "codes"),
        ]));

    [Fact]
    public void ASuccessHasNoProblems()
    {
        var problems = Problems.Of(ApiResult.Success(200, default(Done)));

        problems.ShouldBeSameAs(Problems.None);
        problems.Any.ShouldBeFalse();
        problems.IsStale.ShouldBeFalse();
    }

    [Theory]
    [InlineData("code", "The code is invalid.")]
    [InlineData("locales", "The second locale is invalid. The third locale is invalid.")]
    [InlineData("locales[2]", "The third locale is invalid.")]
    [InlineData("labels", "The label is too long.")]
    public void TheMessagesOfAFieldIncludeThoseOfItsItems(string field, string messages)
    {
        Some.Has(field).ShouldBeTrue();
        Some.For(field).ShouldBe(messages);
    }

    [Fact]
    public void AFieldWithoutErrorsHasNoMessages()
    {
        Some.Has("name").ShouldBeFalse();
        Some.For("name").ShouldBeNull();
    }

    [Fact]
    public void TheOtherErrorsAreThoseAboutNoneOfTheFields()
    {
        Some.Except(["code", "locales", "labels"]).Select(error => error.Code).ShouldBe(["channel.in_use", "code.other"]);
    }

    [Fact]
    public void AStaleChangeIsRecognized()
    {
        var problems = Problems.Of(ApiResult.Failure<Done>(412, [Error("request.precondition_failed", "Changed.", null)]));

        problems.IsStale.ShouldBeTrue();
        problems.Status.ShouldBe(412);
    }

    private static ApiError Error(string code, string message, string? field) =>
        new(code, message, field is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["field"] = field });
}
