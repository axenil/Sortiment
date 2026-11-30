using System.Net;
using System.Text.Json.Nodes;
using Sortiment.Core.Catalog;
using Sortiment.Core.Categories;
using Sortiment.Core.Families;
using Sortiment.Core.Products;
using Sortiment.Testing;

namespace Sortiment.Api.Tests;

public sealed class CategoryTreeApiTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task CategoriesAreAddedMovedAndRemovedAsync()
    {
        var etag = ETagOf(await PostAsync("/api/v1/category-trees", new { code = "web_shop" }));
        etag = await ChangeAsync(PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "clothing" }, etag));
        etag = await ChangeAsync(PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "t_shirts", parent = "clothing", labels = new Dictionary<string, string> { ["sv-SE"] = "T-tröjor" } }, etag));
        var withSale = await PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "sale" }, etag);

        var tree = await ReadAsync(withSale, HttpStatusCode.OK);
        Categories(tree).ShouldBe(["clothing", "clothing/t_shirts", "sale"]);
        tree["categories"]![1]!["labels"]!["sv-SE"]!.GetValue<string>().ShouldBe("T-tröjor");

        var moved = await PostAsync("/api/v1/category-trees/web_shop/categories/sale/move", new { parent = (string?)null, position = 0 }, ETagOf(withSale));
        Categories(await ReadAsync(moved, HttpStatusCode.OK)).ShouldBe(["sale", "clothing", "clothing/t_shirts"]);
        var nested = await PostAsync("/api/v1/category-trees/web_shop/categories/t_shirts/move", new { parent = "sale", position = 0 }, ETagOf(moved));
        Categories(await ReadAsync(nested, HttpStatusCode.OK)).ShouldBe(["sale", "sale/t_shirts", "clothing"]);
        etag = ETagOf(nested);

        Codes(await ProblemAsync(await DeleteAsync("/api/v1/category-trees/web_shop/categories/sale", etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["category_tree.category_has_children"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/category-trees/web_shop/categories/sale/move", new { parent = "t_shirts", position = 0 }, etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["category_tree.move_into_own_subtree"]);

        var removed = await DeleteAsync("/api/v1/category-trees/web_shop/categories/t_shirts", etag);
        Categories(await ReadAsync(removed, HttpStatusCode.OK)).ShouldBe(["sale", "clothing"]);
    }

    [Fact]
    public async Task ReferencesInTheBodyAndTheUrlFailDifferentlyAsync()
    {
        var etag = ETagOf(await PostAsync("/api/v1/category-trees", new { code = "web_shop" }));

        var unknownParent = await PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "t_shirts", parent = "clothing" }, etag);
        var error = (await ProblemAsync(unknownParent, HttpStatusCode.UnprocessableEntity)).ShouldHaveSingleItem();
        error["code"]!.GetValue<string>().ShouldBe("request.unknown_reference");
        error["context"]!["field"]!.GetValue<string>().ShouldBe("parent");

        var unknownCategory = await PostAsync("/api/v1/category-trees/web_shop/categories/clothing/move", new { position = 0 }, etag);
        Codes(await ProblemAsync(unknownCategory, HttpStatusCode.NotFound)).ShouldBe(["category_tree.category_not_found"]);

        var noPosition = await PostAsync("/api/v1/category-trees/web_shop/categories/clothing/move", new { parent = (string?)null }, etag);
        Codes(await ProblemAsync(noPosition, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);
    }

    [Fact]
    public async Task CategoryCodesAreUniqueAcrossTreesAsync()
    {
        var webShop = ETagOf(await PostAsync("/api/v1/category-trees", new { code = "web_shop" }));
        (await PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "sale" }, webShop)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var print = ETagOf(await PostAsync("/api/v1/category-trees", new { code = "print" }));

        var taken = await PostAsync("/api/v1/category-trees/print/categories", new { code = "sale" }, print);

        Codes(await ProblemAsync(taken, HttpStatusCode.Conflict)).ShouldBe(["storage.code_taken"]);
    }

    [Fact]
    public async Task ACategoryWithProductsCannotBeRemovedAsync()
    {
        var etag = ETagOf(await PostAsync("/api/v1/category-trees", new { code = "web_shop" }));
        etag = await ChangeAsync(PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "sale" }, etag));
        await WithStoreAsync(async store =>
        {
            var family = Family.Create(FamilyCode.Parse("t_shirts")).Value;
            (await store.SaveAsync(family, Token)).ShouldSucceed();
            var schema = (await store.FindFamilySchemaAsync(family.Id, Token))!;
            var tree = (await store.FindCategoryTreeAsync(CategoryTreeCode.Parse("web_shop"), Token))!;
            var product = Product.Create(Sku.Parse("TS-001"), schema).Value;
            product.AddCategory(tree, CategoryCode.Parse("sale")).ShouldSucceed();
            (await store.SaveAsync(new ProductBatch([product], []), Token)).ShouldSucceed();
        });

        var response = await DeleteAsync("/api/v1/category-trees/web_shop/categories/sale", etag);

        Codes(await ProblemAsync(response, HttpStatusCode.Conflict)).ShouldBe(["storage.in_use"]);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/category-trees/web_shop", etag), HttpStatusCode.Conflict)).ShouldBe(["storage.in_use"]);
    }

    /// <summary>
    /// Gets the categories of a tree in order, each as its parent's code and its own, for example <c>clothing/t_shirts</c>.
    /// </summary>
    private static List<string> Categories(JsonObject tree) =>
        tree["categories"]!.AsArray()
            .Select(category => category!["parent"] is { } parent
                ? $"{parent.GetValue<string>()}/{category["code"]!.GetValue<string>()}"
                : category["code"]!.GetValue<string>())
            .ToList();

    private static async Task<string> ChangeAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        await ReadAsync(response, HttpStatusCode.OK);
        return ETagOf(response);
    }
}
