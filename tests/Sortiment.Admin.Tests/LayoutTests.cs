using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using Sortiment.Admin.Components.Layout;

namespace Sortiment.Admin.Tests;

public sealed class LayoutTests : BunitContext
{
    public LayoutTests()
    {
        Services.AddMudServices();
        Services.AddSingleton<AntiforgeryStateProvider>(new FixedAntiforgery());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TheLayoutShowsThePageAndTheSignedInAccount()
    {
        AddAuthorization().SetAuthorized("Editor");

        var layout = Render<MainLayout>(parameters => parameters
            .Add(layout => layout.Body, builder => builder.AddContent(0, "The page")));

        layout.Markup.ShouldContain("The page");
        layout.Find(".account-name").TextContent.ShouldBe("Editor");
        layout.Find("form").GetAttribute("action").ShouldBe("account/sign-out");
    }

    [Fact]
    public void TheMenuLinksToTheStartPageAtTheBaseAddress()
    {
        var menu = Render<NavMenu>();

        var link = menu.Find("a");

        link.GetAttribute("href").ShouldBe(string.Empty);
        link.TextContent.Trim().ShouldBe("Home");
    }

    [Fact]
    public void TheMenuLinksToTheChannels()
    {
        var menu = Render<NavMenu>();

        menu.FindAll("a").ShouldContain(link => link.GetAttribute("href") == "channels" && link.TextContent.Trim() == "Channels");
    }

    private sealed class FixedAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken GetAntiforgeryToken() => new("token", "__RequestVerificationToken");
    }
}
