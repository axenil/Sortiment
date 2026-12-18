using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Sortiment.Admin.Tests;

/// <summary>
/// A test that renders admin pages with bUnit, with a client of the real API.
/// </summary>
public abstract class PageTest : ClientTest
{
    private bool _popovers;

    protected PageTest(PostgreSqlServer postgres)
        : base(postgres)
    {
        Bunit.Services.AddMudServices();
        Bunit.Services.AddSingleton<AntiforgeryStateProvider>(new FixedAntiforgery());
        Bunit.Services.AddSingleton(_ => Api);
        Bunit.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    /// <summary>
    /// Gets the bUnit context that renders the pages.
    /// </summary>
    protected BunitContext Bunit { get; } = new();

    /// <summary>
    /// Gets the address the pages navigated to, relative to the base address.
    /// </summary>
    protected string NavigatedTo
    {
        get
        {
            var navigation = Bunit.Services.GetRequiredService<NavigationManager>();
            return navigation.ToBaseRelativePath(navigation.Uri);
        }
    }

    /// <summary>
    /// Renders a page, with the popover provider that MudBlazor's menus and selects need.
    /// </summary>
    protected IRenderedComponent<TPage> RenderPage<TPage>(Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
    {
        if (!_popovers)
        {
            Bunit.Render<MudPopoverProvider>();
            _popovers = true;
        }

        return Bunit.Render(parameters);
    }

    public override async ValueTask DisposeAsync()
    {
        await Bunit.DisposeAsync();
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken GetAntiforgeryToken() => new("token", "__RequestVerificationToken");
    }
}
