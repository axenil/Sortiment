using Sortiment.Core.Channels;
using Sortiment.Core.Tests.Fixtures;
using static Sortiment.Core.Tests.Assets.AssetTestData;
using static Sortiment.Core.Tests.Fixtures.TShirtCatalog;

namespace Sortiment.Core.Tests;

/// <summary>
/// Every definition entity with labels has the same label members and rules (ADR 0019).
/// </summary>
public sealed class LabelTests
{
    private static readonly Locale Finnish = Locale.Parse("fi-FI");

    private readonly TShirtCatalog _catalog = new();

    public static TheoryData<string> Entities =>
        ["channel", "attribute", "family", "family variant", "category tree", "asset family"];

    [Theory]
    [MemberData(nameof(Entities))]
    public void ANewEntityHasNoLabels(string entity)
    {
        var labeled = Labeled(entity);

        labeled.Labels().ShouldBeEmpty();
        labeled.Get(Swedish).ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(Entities))]
    public void LabelsAreSetPerLocale(string entity)
    {
        var labeled = Labeled(entity);

        labeled.Set(Swedish, "T-tröjor").ShouldSucceed();
        labeled.Set(English, "T-shirts").ShouldSucceed();

        labeled.Get(Swedish).ShouldBe("T-tröjor");
        labeled.Get(English).ShouldBe("T-shirts");
        labeled.Labels().ShouldBe(
            new Dictionary<Locale, string> { [Swedish] = "T-tröjor", [English] = "T-shirts" },
            ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(Entities))]
    public void SettingALabelReplacesTheLabelInThatLocale(string entity)
    {
        var labeled = Labeled(entity);
        labeled.Set(Swedish, "T-tröjor").ShouldSucceed();

        labeled.Set(Swedish, "T-shirts").ShouldSucceed();

        labeled.Get(Swedish).ShouldBe("T-shirts");
        labeled.Labels().Count.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(Entities))]
    public void RemovingALabelReportsWhetherThereWasOne(string entity)
    {
        var labeled = Labeled(entity);
        labeled.Set(Swedish, "T-tröjor").ShouldSucceed();

        labeled.Remove(Swedish).ShouldBeTrue();
        labeled.Remove(Swedish).ShouldBeFalse();

        labeled.Get(Swedish).ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(Entities))]
    public void AnInvalidLabelIsRejectedAndTheOldLabelIsKept(string entity)
    {
        var labeled = Labeled(entity);
        labeled.Set(Swedish, "T-tröjor").ShouldSucceed();

        labeled.Set(Swedish, "").Errors.ShouldHaveSingleItem().Code.ShouldBe("label.empty");

        labeled.Get(Swedish).ShouldBe("T-tröjor");
    }

    [Fact]
    public void LabelsCanBeInAnyLocale()
    {
        _catalog.Ecommerce.HasLocale(Finnish).ShouldBeFalse();

        _catalog.Ecommerce.SetLabel(Finnish, "Verkkokauppa").ShouldSucceed();

        _catalog.Ecommerce.GetLabel(Finnish).ShouldBe("Verkkokauppa");
    }

    [Fact]
    public void ThereIsNoFallbackToOtherLocales()
    {
        var channel = _catalog.Ecommerce;
        channel.SetLabel(Swedish, "Webbutik").ShouldSucceed();

        channel.GetLabel(Locale.Parse("sv-FI")).ShouldBeNull();
        channel.GetLabel(Locale.Parse("sv")).ShouldBeNull();
    }

    [Fact]
    public void LabelsAreNotTrimmed()
    {
        _catalog.Ecommerce.SetLabel(Swedish, " Webbutik ").ShouldSucceed();

        _catalog.Ecommerce.GetLabel(Swedish).ShouldBe(" Webbutik ");
    }

    [Fact]
    public void LabelsDoNotHaveToBeUnique()
    {
        _catalog.Ecommerce.SetLabel(Swedish, "Kläder").ShouldSucceed();
        _catalog.Print.SetLabel(Swedish, "Kläder").ShouldSucceed();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void ALabelCannotBeEmpty(string? text)
    {
        var error = _catalog.Ecommerce.SetLabel(Swedish, text).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("label.empty");
        error.Context[ErrorContextKeys.Locale].ShouldBe("sv-SE");
    }

    [Fact]
    public void ALabelCanBe255CharactersLong()
    {
        _catalog.Ecommerce.SetLabel(Swedish, new string('a', 255)).ShouldSucceed();
    }

    [Fact]
    public void ALabelCannotBeLongerThan255Characters()
    {
        var error = _catalog.Ecommerce.SetLabel(Swedish, new string('a', 256)).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("label.too_long");
        error.Message.ShouldContain("256");
        error.Context[ErrorContextKeys.Locale].ShouldBe("sv-SE");
    }

    [Theory]
    [InlineData("T-shirts\nof linen")]
    [InlineData("T-​shirts")]
    [InlineData("‮strihS-T")]
    public void ALabelCannotContainControlOrInvisibleCharacters(string text)
    {
        var error = _catalog.Ecommerce.SetLabel(Swedish, text).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("label.invalid_characters");
        error.Context[ErrorContextKeys.Locale].ShouldBe("sv-SE");
        error.Context[ErrorContextKeys.Value].ShouldBe(InputEcho.Format(text));
    }

    [Fact]
    public void ALongLabelWithInvalidCharactersGetsBothErrors()
    {
        var errors = _catalog.Ecommerce.SetLabel(Swedish, new string('a', 300) + "\n").Errors;

        errors.Select(error => error.Code).ShouldBe(["label.too_long", "label.invalid_characters"]);
    }

    [Fact]
    public void RestoredLabelsAreNotRevalidated()
    {
        var tooLong = new string('a', 300);

        var channel = Channel.Restore(
            ChannelId.New(),
            ChannelCode.Parse("ecommerce"),
            [Swedish],
            new Dictionary<Locale, string> { [Swedish] = tooLong });

        channel.GetLabel(Swedish).ShouldBe(tooLong);
    }

    [Fact]
    public void RestoringANullLabelThrows()
    {
        Should.Throw<ArgumentNullException>(() => Channel.Restore(
            ChannelId.New(),
            ChannelCode.Parse("ecommerce"),
            [Swedish],
            new Dictionary<Locale, string> { [Swedish] = null! }));
    }

    private LabeledEntity Labeled(string entity)
    {
        switch (entity)
        {
            case "channel":
                var channel = _catalog.Ecommerce;
                return new(() => channel.Labels, channel.GetLabel, channel.SetLabel, channel.RemoveLabel);
            case "attribute":
                var attribute = _catalog.Name;
                return new(() => attribute.Labels, attribute.GetLabel, attribute.SetLabel, attribute.RemoveLabel);
            case "family":
                var family = _catalog.TShirts;
                return new(() => family.Labels, family.GetLabel, family.SetLabel, family.RemoveLabel);
            case "family variant":
                var familyVariant = _catalog.ByColorAndSize;
                return new(() => familyVariant.Labels, familyVariant.GetLabel, familyVariant.SetLabel, familyVariant.RemoveLabel);
            case "category tree":
                var tree = _catalog.WebShop;
                return new(() => tree.Labels, tree.GetLabel, tree.SetLabel, tree.RemoveLabel);
            case "asset family":
                var assetFamily = Packshots();
                return new(() => assetFamily.Labels, assetFamily.GetLabel, assetFamily.SetLabel, assetFamily.RemoveLabel);
            default:
                throw new ArgumentOutOfRangeException(nameof(entity), entity, null);
        }
    }

    private sealed record LabeledEntity(
        Func<IReadOnlyDictionary<Locale, string>> Labels,
        Func<Locale, string?> Get,
        Func<Locale, string?, Result> Set,
        Func<Locale, bool> Remove);
}
