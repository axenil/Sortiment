using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Sortiment.Admin.Api;
using Sortiment.Admin.Components.Forms;

namespace Sortiment.Admin.Tests;

public sealed class FormComponentTests : BunitContext
{
    public FormComponentTests()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Render<MudPopoverProvider>();
    }

    [Fact]
    public void TheAlertShowsTheErrorsThatAreNotAboutTheFormsFields()
    {
        var problems = Failure(400, ("The code is invalid.", "code"), ("The channel is in use.", null), ("The label is too long.", "text"));

        var alert = Render<ProblemAlert>(parameters => parameters
            .Add(alert => alert.Problems, problems)
            .Add(alert => alert.Fields, ["code"]));

        alert.FindAll("li").Select(item => item.TextContent).ShouldBe(["The channel is in use.", "The label is too long."]);
        alert.Markup.ShouldNotContain("The code is invalid.");
    }

    [Fact]
    public void TheAlertShowsNothingWhenEveryErrorIsShownByAField()
    {
        var alert = Render<ProblemAlert>(parameters => parameters
            .Add(alert => alert.Problems, Failure(400, ("The code is invalid.", "code")))
            .Add(alert => alert.Fields, ["code"]));

        alert.FindAll(".problem-alert").ShouldBeEmpty();
    }

    [Fact]
    public void TheAlertOffersToReloadAfterAStaleChange()
    {
        var reloaded = false;
        var alert = Render<ProblemAlert>(parameters => parameters
            .Add(alert => alert.Problems, Failure(412, ("The channel 'ecommerce' has changed since the version in If-Match.", null)))
            .Add(alert => alert.OnReload, () => reloaded = true));

        alert.Find(".stale").TextContent.ShouldContain("Someone else changed this");
        alert.Markup.ShouldNotContain("If-Match");

        alert.Find("button.reload").Click();

        reloaded.ShouldBeTrue();
    }

    [Fact]
    public void TheLabelsEditorSavesAnEditedLabel()
    {
        var changes = new List<string>();
        var editor = RenderLabels(
            new Dictionary<string, string> { ["sv-SE"] = "Webbshop" },
            ["sv-SE"],
            onSet: (locale, text) => changes.Add($"{locale}={text}"));

        editor.Find("button.save").HasAttribute("disabled").ShouldBeTrue();
        editor.Find(".label-row input").Input("Nätbutik");
        editor.Find("button.save").Click();

        changes.ShouldBe(["sv-SE=Nätbutik"]);
    }

    [Fact]
    public void TheLabelsEditorRemovesALabel()
    {
        var removed = new List<string>();
        var editor = RenderLabels(
            new Dictionary<string, string> { ["sv-SE"] = "Webbshop" },
            ["sv-SE"],
            onRemove: removed.Add);

        editor.Find("button.remove").Click();

        removed.ShouldBe(["sv-SE"]);
    }

    [Fact]
    public void TheLabelsEditorAddsALabelInTheFirstLocaleWithoutOne()
    {
        var changes = new List<string>();
        var editor = RenderLabels(
            new Dictionary<string, string> { ["sv-SE"] = "Webbshop" },
            ["sv-SE", "nb-NO", "en-GB"],
            onSet: (locale, text) => changes.Add($"{locale}={text}"));

        editor.Find(".new-label input[aria-label='New label']").Input("Web shop");
        editor.Find("button.add").Click();

        changes.ShouldBe(["en-GB=Web shop"]);
    }

    [Fact]
    public void TheLabelsEditorShowsTheErrorsOfAChange()
    {
        var editor = RenderLabels(
            new Dictionary<string, string> { ["sv-SE"] = "Webbshop" },
            ["sv-SE"],
            result: Failure(422, ("The label is too long.", null)));

        editor.Find("button.remove").Click();

        editor.Find(".problem-alert").TextContent.ShouldContain("The label is too long.");
    }

    [Fact]
    public void TheLabelsEditorExplainsWhyNothingCanBeLabelled()
    {
        var editor = RenderLabels(new Dictionary<string, string>(), []);

        editor.FindAll(".new-label").ShouldBeEmpty();
        editor.Markup.ShouldContain("Add a locale to a channel");
    }

    private IRenderedComponent<LabelsEditor> RenderLabels(
        Dictionary<string, string> labels,
        string[] locales,
        Action<string, string>? onSet = null,
        Action<string>? onRemove = null,
        Problems? result = null) =>
        Render<LabelsEditor>(parameters => parameters
            .Add(editor => editor.Labels, labels)
            .Add(editor => editor.Locales, locales)
            .Add(editor => editor.OnSet, (locale, text) =>
            {
                onSet?.Invoke(locale, text);
                return Task.FromResult(result ?? Problems.None);
            })
            .Add(editor => editor.OnRemove, locale =>
            {
                onRemove?.Invoke(locale);
                return Task.FromResult(result ?? Problems.None);
            }));

    private static Problems Failure(int status, params (string Message, string? Field)[] errors) =>
        Problems.Of(ApiResult.Failure<Done>(
            status,
            [.. errors.Select(error => new ApiError(
                "an.error",
                error.Message,
                error.Field is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["field"] = error.Field }))]));
}
