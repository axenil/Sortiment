using Bunit;
using Sortiment.Admin.Api;
using Sortiment.Admin.Components.Pages.Channels;

namespace Sortiment.Admin.Tests;

public sealed class ChannelPageTests(PostgreSqlServer postgres) : PageTest(postgres)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task TheListShowsTheChannelsWithTheirLabelsAndLocalesAsync()
    {
        await CreateAsync("print", ["sv-SE"]);
        await CreateAsync("ecommerce", ["sv-SE", "en-GB"], new Dictionary<string, string> { ["en-GB"] = "Web shop" });

        var page = RenderPage<ChannelList>();

        page.WaitForAssertion(
            () => page.FindAll(".channels tbody tr").Select(row => string.Join("|", row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()))).ShouldBe(["ecommerce|Web shop|sv-SE, en-GB", "print||sv-SE"]),
            Wait);
        page.Find(".channels a").GetAttribute("href").ShouldBe("channels/ecommerce");
    }

    [Fact]
    public void TheListSaysWhenThereAreNoChannels()
    {
        var page = RenderPage<ChannelList>();

        page.WaitForAssertion(() => page.Find(".no-channels").TextContent.ShouldBe("There are no channels yet."), Wait);
    }

    [Fact]
    public async Task ANewChannelIsCreatedAndOpenedAsync()
    {
        var page = RenderPage<NewChannelPage>();

        page.Find(".code input").Input("ecommerce");
        page.Find(".locale input").Input("sv-SE");
        page.Find("button.add-locale").Click();
        page.Find(".locale input").Input("en-GB");
        page.Find("button.create").Click();

        page.WaitForAssertion(() => NavigatedTo.ShouldBe("channels/ecommerce"), Wait);
        var created = (await Api.GetChannelAsync("ecommerce", Token)).Value!.Value;
        created.Locales.ShouldBe(["sv-SE", "en-GB"]);
    }

    [Fact]
    public void TheErrorsOfANewChannelAreShownByTheirFields()
    {
        var page = RenderPage<NewChannelPage>();

        page.Find(".code input").Input("Web Shop");
        page.Find(".locale input").Input("not a locale");
        page.Find("button.add-locale").Click();
        page.Find("button.create").Click();

        page.WaitForAssertion(() => page.Find(".code .mud-input-helper-text").TextContent.ShouldNotBeEmpty(), Wait);
        page.Find(".locale .mud-input-helper-text").TextContent.ShouldNotBeEmpty();
        NavigatedTo.ShouldBeEmpty();
    }

    [Fact]
    public async Task ALocaleIsAddedToAChannelAndRemovedAsync()
    {
        await CreateAsync("ecommerce", ["sv-SE"]);
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "ecommerce"));
        page.WaitForAssertion(() => page.Find(".channel-code"), Wait);

        page.Find(".new-locale input").Input("en-GB");
        page.Find("button.add-locale").Click();

        page.WaitForAssertion(() => page.FindAll(".locales .mud-chip").Select(chip => chip.TextContent.Trim()).ShouldBe(["sv-SE", "en-GB"]), Wait);
        (await Api.GetChannelAsync("ecommerce", Token)).Value!.Value.Locales.ShouldBe(["sv-SE", "en-GB"]);

        page.FindAll(".locales .mud-chip-close-button")[0].Click();

        page.WaitForAssertion(() => page.FindAll(".locales .mud-chip").Select(chip => chip.TextContent.Trim()).ShouldBe(["en-GB"]), Wait);
        page.FindAll(".locales .mud-chip-close-button").ShouldBeEmpty();
    }

    [Fact]
    public async Task AnInvalidLocaleIsShownByItsFieldAsync()
    {
        await CreateAsync("ecommerce", ["sv-SE"]);
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "ecommerce"));
        page.WaitForAssertion(() => page.Find(".channel-code"), Wait);

        page.Find(".new-locale input").Input("not a locale");
        page.Find("button.add-locale").Click();

        page.WaitForAssertion(() => page.Find(".new-locale .mud-input-helper-text").TextContent.ShouldNotBeEmpty(), Wait);
    }

    [Fact]
    public async Task AChannelIsLabelledInTheLocalesOfTheChannelsAsync()
    {
        await CreateAsync("print", ["de-DE"]);
        await CreateAsync("ecommerce", ["sv-SE"]);
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "ecommerce"));
        page.WaitForAssertion(() => page.Find(".new-label"), Wait);

        page.Find(".new-label input[aria-label='New label']").Input("Webshop");
        page.Find("button.add").Click();

        page.WaitForAssertion(() => page.Find("h1").TextContent.ShouldBe("Webshop"), Wait);
        (await Api.GetChannelAsync("ecommerce", Token)).Value!.Value.Labels.ShouldBe(new Dictionary<string, string> { ["de-DE"] = "Webshop" });
    }

    [Fact]
    public async Task AChangeToAChannelThatSomeoneElseChangedOffersToReloadAsync()
    {
        var channel = await CreateAsync("ecommerce", ["sv-SE"]);
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "ecommerce"));
        page.WaitForAssertion(() => page.Find(".channel-code"), Wait);
        (await Api.AddChannelLocaleAsync(channel, "en-GB", Token)).IsSuccess.ShouldBeTrue();

        page.Find(".new-locale input").Input("de-DE");
        page.Find("button.add-locale").Click();

        page.WaitForAssertion(() => page.Find(".locales-section .stale"), Wait);
        page.Find(".locales-section button.reload").Click();

        page.WaitForAssertion(() => page.FindAll(".locales .mud-chip").Select(chip => chip.TextContent.Trim()).ShouldBe(["sv-SE", "en-GB"]), Wait);
        page.FindAll(".stale").ShouldBeEmpty();
    }

    [Fact]
    public async Task AChannelIsDeletedAfterConfirmationAsync()
    {
        await CreateAsync("ecommerce", ["sv-SE"]);
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "ecommerce"));
        page.WaitForAssertion(() => page.Find(".channel-code"), Wait);

        page.Find("button.delete").Click();
        page.WaitForElement("button.confirm-delete", Wait).Click();

        page.WaitForAssertion(() => NavigatedTo.ShouldBe("channels"), Wait);
        (await Api.GetChannelAsync("ecommerce", Token)).IsNotFound.ShouldBeTrue();
    }

    [Fact]
    public void AMissingChannelIsReported()
    {
        var page = RenderPage<ChannelPage>(parameters => parameters.Add(page => page.Code, "missing"));

        page.WaitForAssertion(() => page.Find(".problem-alert").TextContent.ShouldContain("missing"), Wait);
    }

    private async Task<Versioned<Channel>> CreateAsync(string code, string[] locales, Dictionary<string, string>? labels = null)
    {
        var created = await Api.CreateChannelAsync(new NewChannel(code, locales, labels), Token);
        created.IsSuccess.ShouldBeTrue();
        return created.Value;
    }
}
