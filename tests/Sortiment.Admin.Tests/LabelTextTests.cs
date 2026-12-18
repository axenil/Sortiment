using Sortiment.Admin.Components.Forms;

namespace Sortiment.Admin.Tests;

public sealed class LabelTextTests
{
    private static readonly Dictionary<string, string> Labels = new() { ["sv-SE"] = "Webbshop", ["en-GB"] = "Web shop" };

    [Fact]
    public void TheLabelInTheFirstPreferredLocaleThatHasOneIsShown() =>
        LabelText.Of(Labels, ["de-DE", "sv-SE", "en-GB"]).ShouldBe("Webbshop");

    [Fact]
    public void WithoutAPreferredLabelTheFirstLocaleInTagOrderIsShown() =>
        LabelText.Of(Labels, ["de-DE"]).ShouldBe("Web shop");

    [Fact]
    public void WithoutLabelsThereIsNothingToShow() =>
        LabelText.Of(new Dictionary<string, string>()).ShouldBeNull();
}
