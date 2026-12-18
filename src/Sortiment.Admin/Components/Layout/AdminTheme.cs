using MudBlazor;

namespace Sortiment.Admin.Components.Layout;

/// <summary>
/// The look of the admin.
/// </summary>
internal static class AdminTheme
{
    /// <summary>
    /// Gets the theme.
    /// </summary>
    public static MudTheme Theme { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#2f5d50",
            AppbarBackground = "#2f5d50",
            Secondary = "#b5651d",
        },
    };
}
