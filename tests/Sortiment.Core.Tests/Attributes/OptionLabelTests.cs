using Sortiment.Core.Attributes;
using Sortiment.Core.Tests.Fixtures;
using static Sortiment.Core.Tests.Fixtures.TShirtCatalog;

namespace Sortiment.Core.Tests.Attributes;

/// <summary>
/// Attribute options are labeled through their attribute's <see cref="SelectSettings"/> (ADR 0019).
/// </summary>
public sealed class OptionLabelTests
{
    private static readonly AttributeOptionCode RedCode = AttributeOptionCode.Parse("red");

    private readonly TShirtCatalog _catalog = new();

    private SelectSettings Colors => _catalog.Color.SettingsAs<SelectSettings>();

    [Fact]
    public void ANewOptionHasNoLabels()
    {
        _catalog.Red.Labels.ShouldBeEmpty();
        _catalog.Red.GetLabel(Swedish).ShouldBeNull();
    }

    [Fact]
    public void AnOptionLabelIsSetPerLocale()
    {
        Colors.SetOptionLabel(RedCode, Swedish, "Röd").ShouldSucceed();
        Colors.SetOptionLabel(RedCode, English, "Red").ShouldSucceed();

        _catalog.Red.GetLabel(Swedish).ShouldBe("Röd");
        _catalog.Red.GetLabel(English).ShouldBe("Red");
        _catalog.Blue.Labels.ShouldBeEmpty();
    }

    [Fact]
    public void SettingAnOptionLabelReplacesTheLabelInThatLocale()
    {
        Colors.SetOptionLabel(RedCode, Swedish, "Röd").ShouldSucceed();

        Colors.SetOptionLabel(RedCode, Swedish, "Rött").ShouldSucceed();

        _catalog.Red.GetLabel(Swedish).ShouldBe("Rött");
        _catalog.Red.Labels.Count.ShouldBe(1);
    }

    [Fact]
    public void RemovingAnOptionLabelReportsWhetherThereWasOne()
    {
        Colors.SetOptionLabel(RedCode, Swedish, "Röd").ShouldSucceed();

        Colors.RemoveOptionLabel(RedCode, Swedish).Value.ShouldBeTrue();
        Colors.RemoveOptionLabel(RedCode, Swedish).Value.ShouldBeFalse();

        _catalog.Red.GetLabel(Swedish).ShouldBeNull();
    }

    [Fact]
    public void AnUnknownOptionCannotBeLabeled()
    {
        var green = AttributeOptionCode.Parse("green");

        var setError = Colors.SetOptionLabel(green, Swedish, "Grön").Errors.ShouldHaveSingleItem();
        var removeError = Colors.RemoveOptionLabel(green, Swedish).Errors.ShouldHaveSingleItem();

        foreach (var error in new[] { setError, removeError })
        {
            error.Code.ShouldBe("attribute.option_not_found");
            error.Context[ErrorContextKeys.Attribute].ShouldBe("color");
            error.Context[ErrorContextKeys.Option].ShouldBe("green");
        }
    }

    [Fact]
    public void AnInvalidOptionLabelIsRejectedAndTheOldLabelIsKept()
    {
        Colors.SetOptionLabel(RedCode, Swedish, "Röd").ShouldSucceed();

        var error = Colors.SetOptionLabel(RedCode, Swedish, "Röd\n").Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe("label.invalid_characters");
        _catalog.Red.GetLabel(Swedish).ShouldBe("Röd");
    }

    [Fact]
    public void RestoredOptionLabelsAreNotRevalidated()
    {
        var attribute = AttributeDefinition.Create(AttributeCode.Parse("color"), AttributeType.SingleSelect).Value;
        var tooLong = new string('a', 300);

        var option = attribute.SettingsAs<SelectSettings>().RestoreOption(
            AttributeOptionId.New(),
            RedCode,
            new Dictionary<Locale, string> { [Swedish] = tooLong });

        option.GetLabel(Swedish).ShouldBe(tooLong);
    }
}
