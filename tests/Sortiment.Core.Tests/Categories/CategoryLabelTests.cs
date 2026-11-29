using Sortiment.Core.Categories;
using Sortiment.Core.Tests.Fixtures;
using static Sortiment.Core.Tests.Fixtures.TShirtCatalog;

namespace Sortiment.Core.Tests.Categories;

/// <summary>
/// Categories are labeled through their <see cref="CategoryTree"/> (ADR 0019).
/// </summary>
public sealed class CategoryLabelTests
{
    private static readonly CategoryCode Linen = CategoryCode.Parse("linen_t_shirts");

    private readonly TShirtCatalog _catalog = new();

    private CategoryTree Tree => _catalog.WebShop;

    [Fact]
    public void ANewCategoryHasNoLabels()
    {
        var category = Tree.AddCategory(CategoryCode.Parse("cotton_t_shirts"), CategoryCode.Parse("t_shirts")).Value;

        category.Labels.ShouldBeEmpty();
        category.GetLabel(Swedish).ShouldBeNull();
    }

    [Fact]
    public void ACategoryLabelIsSetPerLocale()
    {
        Tree.SetCategoryLabel(Linen, Swedish, "T-tröjor i linne").ShouldSucceed();
        Tree.SetCategoryLabel(Linen, English, "Linen t-shirts").ShouldSucceed();

        var category = Tree.FindCategory(Linen)!;
        category.GetLabel(Swedish).ShouldBe("T-tröjor i linne");
        category.GetLabel(English).ShouldBe("Linen t-shirts");
        Tree.FindCategory(category.Id).ShouldBe(category);
        Tree.Categories.ShouldContain(category);
        Tree.Children(_catalog.TShirtCategory.Id).ShouldBe([category]);
    }

    [Fact]
    public void SettingACategoryLabelReplacesTheLabelInThatLocale()
    {
        Tree.SetCategoryLabel(Linen, Swedish, "Linne").ShouldSucceed();

        Tree.SetCategoryLabel(Linen, Swedish, "T-tröjor i linne").ShouldSucceed();

        Tree.FindCategory(Linen)!.Labels.ShouldBe(
            new Dictionary<Locale, string> { [Swedish] = "T-tröjor i linne" });
    }

    [Fact]
    public void RemovingACategoryLabelReportsWhetherThereWasOne()
    {
        Tree.SetCategoryLabel(Linen, Swedish, "T-tröjor i linne").ShouldSucceed();

        Tree.RemoveCategoryLabel(Linen, Swedish).Value.ShouldBeTrue();
        Tree.RemoveCategoryLabel(Linen, Swedish).Value.ShouldBeFalse();

        Tree.FindCategory(Linen)!.GetLabel(Swedish).ShouldBeNull();
    }

    [Fact]
    public void ACategoryKeepsItsLabelsWhenItIsMoved()
    {
        Tree.SetCategoryLabel(Linen, Swedish, "T-tröjor i linne").ShouldSucceed();

        Tree.MoveCategory(Linen, CategoryCode.Parse("summer"), 0).ShouldSucceed();

        var moved = Tree.FindCategory(Linen)!;
        moved.ParentId.ShouldBe(_catalog.Summer.Id);
        moved.GetLabel(Swedish).ShouldBe("T-tröjor i linne");
    }

    [Fact]
    public void AnUnknownCategoryCannotBeLabeled()
    {
        var wool = CategoryCode.Parse("wool");

        var setError = Tree.SetCategoryLabel(wool, Swedish, "Ull").Errors.ShouldHaveSingleItem();
        var removeError = Tree.RemoveCategoryLabel(wool, Swedish).Errors.ShouldHaveSingleItem();

        foreach (var error in new[] { setError, removeError })
        {
            error.Code.ShouldBe("category_tree.category_not_found");
            error.Context[ErrorContextKeys.Category].ShouldBe("wool");
        }
    }

    [Fact]
    public void AnInvalidCategoryLabelIsRejectedAndTheOldLabelIsKept()
    {
        Tree.SetCategoryLabel(Linen, Swedish, "Linne").ShouldSucceed();

        Tree.SetCategoryLabel(Linen, Swedish, " ").Errors.ShouldHaveSingleItem().Code.ShouldBe("label.empty");

        Tree.FindCategory(Linen)!.GetLabel(Swedish).ShouldBe("Linne");
    }

    [Fact]
    public void CategoriesWithTheSameLabelsAreEqual()
    {
        var id = CategoryId.New();
        var labels = new Dictionary<Locale, string> { [Swedish] = "Linne", [English] = "Linen" };
        var sameLabelsInOtherOrder = new Dictionary<Locale, string> { [English] = "Linen", [Swedish] = "Linne" };

        var category = new Category(id, Linen, null, labels);

        category.ShouldBe(new Category(id, Linen, null, sameLabelsInOtherOrder));
        category.GetHashCode().ShouldBe(new Category(id, Linen, null, sameLabelsInOtherOrder).GetHashCode());
        category.ShouldNotBe(new Category(id, Linen, null));
        category.ShouldNotBe(new Category(id, Linen, null, new Dictionary<Locale, string> { [Swedish] = "Linne" }));
    }

    [Fact]
    public void ACategoryKeepsACopyOfItsLabels()
    {
        var labels = new Dictionary<Locale, string> { [Swedish] = "Linne" };
        var category = new Category(CategoryId.New(), Linen, null, labels);

        labels[Swedish] = "Ull";

        category.GetLabel(Swedish).ShouldBe("Linne");
    }

    [Fact]
    public void RestoredCategoryLabelsAreNotRevalidated()
    {
        var tooLong = new string('a', 300);
        var category = new Category(CategoryId.New(), Linen, null, new Dictionary<Locale, string> { [Swedish] = tooLong });

        var tree = CategoryTree.Restore(CategoryTreeId.New(), CategoryTreeCode.Parse("web_shop"), [category]);

        tree.FindCategory(Linen)!.GetLabel(Swedish).ShouldBe(tooLong);
    }
}
