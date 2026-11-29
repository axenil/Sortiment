using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Categories;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Core.Measurements;

namespace Sortiment.Samples.Catalog;

/// <summary>
/// The definitions of a small clothing catalog: two channels, the attributes of t-shirts, a family that varies by
/// color and size, and a web shop category tree. Everything has labels in Swedish and English.
/// </summary>
internal sealed class Definitions
{
    public static readonly Locale Swedish = Locale.Parse("sv-SE");
    public static readonly Locale English = Locale.Parse("en-GB");

    public Definitions()
    {
        WebShop = Channel.Create(ChannelCode.Parse("web_shop"), [Swedish, English]).Value;
        Label(WebShop.SetLabel, "Webbutik", "Web shop");
        Print = Channel.Create(ChannelCode.Parse("print"), [Swedish]).Value;
        Label(Print.SetLabel, "Tryckt katalog", "Print catalog");

        Name = NewAttribute("name", AttributeType.Text, "Namn", "Name", isLocalizable: true);
        Description = NewAttribute("description", AttributeType.TextArea, "Beskrivning", "Description", isLocalizable: true);
        Color = NewAttribute("color", AttributeType.SingleSelect, "Färg", "Colour");
        AddOption(Color, "red", "Röd", "Red");
        AddOption(Color, "blue", "Blå", "Blue");
        Size = NewAttribute("size", AttributeType.SingleSelect, "Storlek", "Size");
        AddOption(Size, "s", "S", "S");
        AddOption(Size, "m", "M", "M");
        Gtin = NewAttribute("gtin", AttributeType.Identifier, "GTIN", "GTIN");
        Weight = AttributeDefinition.CreateMeasurement(AttributeCode.Parse("weight"), MeasurementFamilies.Weight).Value;
        Label(Weight.SetLabel, "Vikt", "Weight");

        TShirts = Family.Create(FamilyCode.Parse("t_shirts")).Value;
        Label(TShirts.SetLabel, "T-tröjor", "T-shirts");
        foreach (var attribute in Attributes)
        {
            Check(TShirts.AddAttribute(attribute));
            Check(TShirts.RequireAttribute(attribute, WebShop.Id));
        }

        Check(TShirts.RequireAttribute(Name, Print.Id));

        ByColorAndSize = FamilyVariant.Create(
                FamilyVariantCode.Parse("by_color_and_size"),
                FamilySchema.Create(TShirts, Attributes).Value,
                [Color.Code, Size.Code],
                [Gtin.Code, Weight.Code])
            .Value;
        Label(ByColorAndSize.SetLabel, "Per färg och storlek", "By colour and size");

        Categories = CategoryTree.Create(CategoryTreeCode.Parse("web_shop_menu")).Value;
        Check(Categories.AddCategory(CategoryCode.Parse("clothing"), null));
        Check(Categories.AddCategory(CategoryCode.Parse("t_shirts"), CategoryCode.Parse("clothing")));
        Check(Categories.SetCategoryLabel(CategoryCode.Parse("t_shirts"), Swedish, "T-tröjor"));
        Check(Categories.SetCategoryLabel(CategoryCode.Parse("t_shirts"), English, "T-shirts"));
    }

    public Channel WebShop { get; }

    public Channel Print { get; }

    public AttributeDefinition Name { get; }

    public AttributeDefinition Description { get; }

    public AttributeDefinition Color { get; }

    public AttributeDefinition Size { get; }

    public AttributeDefinition Gtin { get; }

    public AttributeDefinition Weight { get; }

    public IReadOnlyList<AttributeDefinition> Attributes => [Name, Description, Color, Size, Gtin, Weight];

    public Family TShirts { get; }

    public FamilyVariant ByColorAndSize { get; }

    public CategoryTree Categories { get; }

    private static AttributeDefinition NewAttribute(
        string code,
        AttributeType type,
        string swedish,
        string english,
        bool isLocalizable = false)
    {
        var attribute = AttributeDefinition.Create(AttributeCode.Parse(code), type, isLocalizable).Value;
        Label(attribute.SetLabel, swedish, english);
        return attribute;
    }

    private static void AddOption(AttributeDefinition attribute, string code, string swedish, string english)
    {
        var settings = attribute.SettingsAs<SelectSettings>();
        var option = AttributeOptionCode.Parse(code);
        Check(settings.AddOption(option));
        Check(settings.SetOptionLabel(option, Swedish, swedish));
        Check(settings.SetOptionLabel(option, English, english));
    }

    private static void Label(Func<Locale, string?, Result> setLabel, string swedish, string english)
    {
        Check(setLabel(Swedish, swedish));
        Check(setLabel(English, english));
    }

    private static void Check(Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Message)));
        }
    }

    private static void Check<T>(Result<T> result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Message)));
        }
    }
}
