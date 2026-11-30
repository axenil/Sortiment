using System.Net;
using System.Text.Json.Nodes;

namespace Sortiment.Api.Tests;

public sealed class ProductApiTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task AProductIsCreatedWithTypedValuesAndItsCompletenessAsync()
    {
        await CreateCatalogAsync();

        var created = await PostAsync("/api/v1/products", new
        {
            sku = "TS-001",
            family = "t_shirts",
            values = new object[]
            {
                new { attribute = "name", locale = "sv-SE", value = new { text = "Basic-tröja" } },
                new { attribute = "color", value = new { option = "red" } },
                new { attribute = "weight", value = new { amount = 180.5m, unit = "g" } },
            },
            categories = new List<string> { "sale" },
        });

        var product = await ReadAsync(created, HttpStatusCode.Created);
        created.Headers.Location!.ToString().ShouldBe("/api/v1/products/TS-001");
        product["family"]!.GetValue<string>().ShouldBe("t_shirts");
        product["enabled"]!.GetValue<bool>().ShouldBeTrue();
        product["model"].ShouldBeNull();
        Strings(product["categories"]).ShouldBe(["sale"]);
        ValuesOf(product).ShouldBe(["color=red", "name/sv-SE=Basic-tröja", "weight=180.5 g"]);

        var completeness = product["completeness"]!.AsArray().ShouldHaveSingleItem()!;
        completeness["channel"]!.GetValue<string>().ShouldBe("ecommerce");
        completeness["complete"]!.GetValue<bool>().ShouldBeFalse();
        var english = completeness["locales"]!.AsArray().Single(locale => locale!["locale"]!.GetValue<string>() == "en-US")!;
        english["required"]!.GetValue<int>().ShouldBe(2);
        english["filled"]!.GetValue<int>().ShouldBe(1);
        english["percentage"]!.GetValue<int>().ShouldBe(50);
        Strings(english["missing"]).ShouldBe(["name"]);

        var read = await Client.GetAsync(new Uri("/api/v1/products/TS-001", UriKind.Relative), Token);
        ValuesOf(await ReadAsync(read, HttpStatusCode.OK)).ShouldBe(["color=red", "name/sv-SE=Basic-tröja", "weight=180.5 g"]);
        ETagOf(read).ShouldBe(ETagOf(created));
    }

    [Fact]
    public async Task ValuesAreSetInOneSaveAndRemovedOneByOneAsync()
    {
        await CreateCatalogAsync();
        var etag = await CreatedAsync(PostAsync("/api/v1/products", new { sku = "TS-001", family = "t_shirts" }));

        var empty = await PutAsync("/api/v1/products/TS-001/values", new { values = Array.Empty<object>() }, etag);
        Codes(await ProblemAsync(empty, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);

        var invalid = await PutAsync("/api/v1/products/TS-001/values", new
        {
            values = new object[]
            {
                new { attribute = "name", locale = "en-US", value = new { text = "Basic tee" } },
                new { attribute = "color", value = new { option = "green" } },
                new { attribute = "size", value = new { text = "M" } },
            },
        }, etag);
        var errors = await ProblemAsync(invalid, HttpStatusCode.BadRequest);
        Codes(errors).ShouldBe(["request.unknown_reference", "request.malformed"]);
        errors.Select(error => error["context"]!["field"]!.GetValue<string>()).ShouldBe(["values[1].value.option", "values[2].value.option"]);

        var notLocalized = await PutAsync("/api/v1/products/TS-001/values", new
        {
            values = new object[] { new { attribute = "color", locale = "en-US", value = new { option = "red" } } },
        }, etag);
        (await ProblemAsync(notLocalized, HttpStatusCode.UnprocessableEntity)).ShouldHaveSingleItem()["context"]!["field"]!
            .GetValue<string>().ShouldBe("values[0]");

        var set = await PutAsync("/api/v1/products/TS-001/values", new
        {
            values = new object[]
            {
                new { attribute = "name", locale = "en-US", value = new { text = "Basic tee" } },
                new { attribute = "name", locale = "sv-SE", value = new { text = "Basic-tröja" } },
                new { attribute = "color", value = new { option = "blue" } },
            },
        }, etag);
        ValuesOf(await ReadAsync(set, HttpStatusCode.OK)).ShouldBe(["color=blue", "name/en-US=Basic tee", "name/sv-SE=Basic-tröja"]);
        etag = ETagOf(set);

        var removed = await DeleteAsync("/api/v1/products/TS-001/values/name?locale=en-US", etag);
        ValuesOf(await ReadAsync(removed, HttpStatusCode.OK)).ShouldBe(["color=blue", "name/sv-SE=Basic-tröja"]);
        etag = ETagOf(removed);

        Codes(await ProblemAsync(await DeleteAsync("/api/v1/products/TS-001/values/name?locale=en-US", etag), HttpStatusCode.NotFound))
            .ShouldBe(["request.not_found"]);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/products/TS-001/values/material", etag), HttpStatusCode.NotFound))
            .ShouldBe(["request.not_found"]);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/products/TS-001/values/color", "\"1\""), HttpStatusCode.PreconditionFailed))
            .ShouldBe(["request.precondition_failed"]);
    }

    [Fact]
    public async Task ProductsAreDisabledRenamedAndMovedBetweenCategoriesAsync()
    {
        await CreateCatalogAsync();
        var etag = await CreatedAsync(PostAsync("/api/v1/products", new { sku = "TS-001", family = "t_shirts" }));
        await CreatedAsync(PostAsync("/api/v1/products", new { sku = "TS-002", family = "t_shirts" }));

        var disabled = await PostAsync("/api/v1/products/TS-001/disable", new { }, etag);
        (await ReadAsync(disabled, HttpStatusCode.OK))["enabled"]!.GetValue<bool>().ShouldBeFalse();
        etag = ETagOf(disabled);

        Codes(await ProblemAsync(await PutAsync("/api/v1/products/TS-001/sku", new { sku = "ts-002" }, etag), HttpStatusCode.Conflict))
            .ShouldBe(["product_target.sku_taken"]);
        var renamed = await PutAsync("/api/v1/products/TS-001/sku", new { sku = "TS-100" }, etag);
        (await ReadAsync(renamed, HttpStatusCode.OK))["sku"]!.GetValue<string>().ShouldBe("TS-100");
        etag = ETagOf(renamed);

        var unknown = await PostAsync("/api/v1/products/TS-100/categories", new { category = "outlet" }, etag);
        (await ProblemAsync(unknown, HttpStatusCode.UnprocessableEntity)).ShouldHaveSingleItem()["context"]!["field"]!
            .GetValue<string>().ShouldBe("category");
        var added = await PostAsync("/api/v1/products/TS-100/categories", new { category = "clothing" }, etag);
        Strings((await ReadAsync(added, HttpStatusCode.OK))["categories"]).ShouldBe(["clothing"]);
        etag = ETagOf(added);

        Codes(await ProblemAsync(await DeleteAsync("/api/v1/products/TS-100/categories/sale", etag), HttpStatusCode.NotFound))
            .ShouldBe(["request.not_found"]);
        var removed = await DeleteAsync("/api/v1/products/TS-100/categories/clothing", etag);
        Strings((await ReadAsync(removed, HttpStatusCode.OK))["categories"]).ShouldBeEmpty();

        var enabled = await PostAsync("/api/v1/products/TS-100/enable", new { }, ETagOf(removed));
        (await ReadAsync(enabled, HttpStatusCode.OK))["enabled"]!.GetValue<bool>().ShouldBeTrue();
        Codes(await ProblemAsync(await Client.GetAsync(new Uri("/api/v1/products/TS-001", UriKind.Relative), Token), HttpStatusCode.NotFound))
            .ShouldBe(["request.not_found"]);
    }

    [Fact]
    public async Task ASimpleProductMovesToAnotherFamilyAsync()
    {
        await CreateCatalogAsync();
        await CreatedAsync(PostAsync("/api/v1/families", new { code = "socks" }));
        var etag = await CreatedAsync(PostAsync("/api/v1/products", new
        {
            sku = "TS-001",
            family = "t_shirts",
            values = new object[] { new { attribute = "color", value = new { option = "red" } } },
        }));

        Codes(await ProblemAsync(await PutAsync("/api/v1/products/TS-001/family", new { family = "shoes" }, etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["request.unknown_reference"]);
        var moved = await PutAsync("/api/v1/products/TS-001/family", new { family = "socks" }, etag);

        var product = await ReadAsync(moved, HttpStatusCode.OK);
        product["family"]!.GetValue<string>().ShouldBe("socks");
        ValuesOf(product).ShouldBeEmpty();
    }

    [Fact]
    public async Task ProductsAreListedInPagesWithFiltersAsync()
    {
        await CreateCatalogAsync();
        await CreatedAsync(PostAsync("/api/v1/families", new { code = "socks" }));
        await CreatedAsync(PostAsync("/api/v1/products", new { sku = "TS-002", family = "t_shirts" }));
        await CreatedAsync(PostAsync("/api/v1/products", new { sku = "ts-001", family = "t_shirts", enabled = false }));
        await CreatedAsync(PostAsync("/api/v1/products", new { sku = "SO-001", family = "socks", categories = new List<string> { "sale" } }));

        var first = await ReadAsync(await GetAsync("/api/v1/products?limit=2"), HttpStatusCode.OK);
        Skus(first).ShouldBe(["SO-001", "ts-001"]);
        first["items"]![0]!["completeness"]!.AsArray().Count.ShouldBe(1);
        var second = await ReadAsync(await GetAsync($"/api/v1/products?limit=2&after={first["next"]}"), HttpStatusCode.OK);
        Skus(second).ShouldBe(["TS-002"]);
        second["next"].ShouldBeNull();

        Skus(await ReadAsync(await GetAsync("/api/v1/products?family=t_shirts&enabledOnly=true"), HttpStatusCode.OK)).ShouldBe(["TS-002"]);
        Skus(await ReadAsync(await GetAsync("/api/v1/products?family=t_shirts&family=socks&category=sale"), HttpStatusCode.OK)).ShouldBe(["SO-001"]);
        Codes(await ProblemAsync(await GetAsync("/api/v1/products?family=shoes"), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["request.unknown_reference"]);
        Codes(await ProblemAsync(await GetAsync("/api/v1/products?limit=101"), HttpStatusCode.BadRequest))
            .ShouldBe(["request.malformed"]);
    }

    [Fact]
    public async Task VariantsInheritFromTheirModelAndDifferInTheirAxesAsync()
    {
        await CreateCatalogAsync();
        var model = await PostAsync("/api/v1/product-models", new
        {
            code = "basic_tee",
            familyVariant = "by_size",
            values = new object[]
            {
                new { attribute = "name", locale = "sv-SE", value = new { text = "Basic-tröja" } },
                new { attribute = "color", value = new { option = "red" } },
            },
            categories = new List<string> { "clothing" },
        });
        var created = await ReadAsync(model, HttpStatusCode.Created);
        model.Headers.Location!.ToString().ShouldBe("/api/v1/product-models/basic_tee");
        created["family"]!.GetValue<string>().ShouldBe("t_shirts");
        created["familyVariant"]!.GetValue<string>().ShouldBe("by_size");

        var onModel = await PostAsync("/api/v1/products", new
        {
            sku = "TS-001-S",
            model = "basic_tee",
            values = new object[] { new { attribute = "color", value = new { option = "blue" } } },
        });
        Codes(await ProblemAsync(onModel, HttpStatusCode.UnprocessableEntity)).ShouldBe(["product.attribute_on_model"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/products", new { sku = "TS-001-S", model = "basic_tee" }), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["product.axis_value_missing"]);

        var small = await PostAsync("/api/v1/products", new
        {
            sku = "TS-001-S",
            model = "basic_tee",
            values = new object[] { new { attribute = "size", value = new { option = "s" } } },
        });
        var variant = await ReadAsync(small, HttpStatusCode.Created);
        variant["model"]!.GetValue<string>().ShouldBe("basic_tee");
        ValuesOf(variant).ShouldBe(["size=s"]);
        Values(variant["inheritedValues"]).ShouldBe(["color=red", "name/sv-SE=Basic-tröja"]);
        Strings(variant["inheritedCategories"]).ShouldBe(["clothing"]);
        var swedish = variant["completeness"]![0]!["locales"]!.AsArray().Single(locale => locale!["locale"]!.GetValue<string>() == "sv-SE")!;
        swedish["percentage"]!.GetValue<int>().ShouldBe(100);

        var sameSize = await PostAsync("/api/v1/products", new
        {
            sku = "TS-001-S2",
            model = "basic_tee",
            values = new object[] { new { attribute = "size", value = new { option = "s" } } },
        });
        Codes(await ProblemAsync(sameSize, HttpStatusCode.Conflict)).ShouldBe(["product.axis_combination_taken"]);
        var medium = await CreatedAsync(PostAsync("/api/v1/products", new
        {
            sku = "TS-001-M",
            model = "basic_tee",
            values = new object[] { new { attribute = "size", value = new { option = "m" } } },
        }));
        var resized = await PutAsync("/api/v1/products/TS-001-M/values", new
        {
            values = new object[] { new { attribute = "size", value = new { option = "s" } } },
        }, medium);
        Codes(await ProblemAsync(resized, HttpStatusCode.Conflict)).ShouldBe(["product.axis_combination_taken"]);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/products/TS-001-M/values/size", medium), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["product.axis_value_required"]);
        Codes(await ProblemAsync(await PutAsync("/api/v1/products/TS-001-M/family", new { family = "t_shirts" }, medium), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["product.family_of_variant"]);

        var renamed = await PutAsync("/api/v1/product-models/basic_tee/values", new
        {
            values = new object[] { new { attribute = "name", locale = "en-US", value = new { text = "Basic tee" } } },
        }, ETagOf(model));
        Values((await ReadAsync(renamed, HttpStatusCode.OK))["values"]).ShouldBe(["color=red", "name/en-US=Basic tee", "name/sv-SE=Basic-tröja"]);

        var variants = await ReadAsync(await GetAsync("/api/v1/product-models/basic_tee/variants"), HttpStatusCode.OK);
        Skus(variants).ShouldBe(["TS-001-M", "TS-001-S"]);
        Values(variants["items"]![0]!["inheritedValues"]).ShouldContain("name/en-US=Basic tee");
    }

    [Fact]
    public async Task AProductModelChangesItsValuesAndCategoriesAsync()
    {
        await CreateCatalogAsync();
        var etag = await CreatedAsync(PostAsync("/api/v1/product-models", new { code = "basic_tee", familyVariant = "by_size" }));

        var variantLevel = await PutAsync("/api/v1/product-models/basic_tee/values", new
        {
            values = new object[] { new { attribute = "size", value = new { option = "s" } } },
        }, etag);
        Codes(await ProblemAsync(variantLevel, HttpStatusCode.UnprocessableEntity)).ShouldBe(["product_model.attribute_not_on_model"]);

        var set = await PutAsync("/api/v1/product-models/basic_tee/values", new
        {
            values = new object[] { new { attribute = "weight", value = new { amount = 0.2m, unit = "kg" } } },
        }, etag);
        Values((await ReadAsync(set, HttpStatusCode.OK))["values"]).ShouldBe(["weight=0.2 kg"]);
        var removed = await DeleteAsync("/api/v1/product-models/basic_tee/values/weight", ETagOf(set));
        Values((await ReadAsync(removed, HttpStatusCode.OK))["values"]).ShouldBeEmpty();

        var added = await PostAsync("/api/v1/product-models/basic_tee/categories", new { category = "sale" }, ETagOf(removed));
        Strings((await ReadAsync(added, HttpStatusCode.OK))["categories"]).ShouldBe(["sale"]);
        var left = await DeleteAsync("/api/v1/product-models/basic_tee/categories/sale", ETagOf(added));
        Strings((await ReadAsync(left, HttpStatusCode.OK))["categories"]).ShouldBeEmpty();

        var read = await GetAsync("/api/v1/product-models/basic_tee");
        await ReadAsync(read, HttpStatusCode.OK);
        ETagOf(read).ShouldBe(ETagOf(left));
        Codes(await ProblemAsync(await GetAsync("/api/v1/product-models/plain_tee"), HttpStatusCode.NotFound)).ShouldBe(["request.not_found"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/product-models", new { code = "basic_tee", familyVariant = "by_size" }), HttpStatusCode.Conflict))
            .ShouldBe(["product_target.model_code_taken"]);
    }

    [Fact]
    public async Task AnOptionThatValuesSelectCannotBeRemovedAsync()
    {
        await CreateCatalogAsync();
        await CreatedAsync(PostAsync("/api/v1/products", new
        {
            sku = "TS-001",
            family = "t_shirts",
            values = new object[] { new { attribute = "color", value = new { option = "red" } } },
        }));
        var color = await GetAsync("/api/v1/attributes/color");
        await ReadAsync(color, HttpStatusCode.OK);

        var used = await DeleteAsync("/api/v1/attributes/color/options/red", ETagOf(color));
        Codes(await ProblemAsync(used, HttpStatusCode.Conflict)).ShouldBe(["attribute.option_in_use"]);

        var unused = await DeleteAsync("/api/v1/attributes/color/options/blue", ETagOf(color));
        (await ReadAsync(unused, HttpStatusCode.OK))["options"]!.AsArray().Count.ShouldBe(1);
    }

    /// <summary>
    /// Creates a channel in two locales, the attributes of t-shirts, the family <c>t_shirts</c> that requires a name
    /// and a color in the channel, the family variant <c>by_size</c>, and a category tree with two categories.
    /// </summary>
    private async Task CreateCatalogAsync()
    {
        await CreatedAsync(PostAsync("/api/v1/channels", new { code = "ecommerce", locales = new List<string> { "sv-SE", "en-US" } }));
        await CreatedAsync(PostAsync("/api/v1/attributes", new { code = "name", type = "text", localizable = true }));
        await CreatedAsync(PostAsync("/api/v1/attributes", new { code = "weight", type = "measurement", measurementFamily = "weight" }));
        foreach (var (attribute, options) in new[] { ("color", new List<string> { "red", "blue" }), ("size", ["s", "m"]) })
        {
            var etag = await CreatedAsync(PostAsync("/api/v1/attributes", new { code = attribute, type = "single_select" }));
            foreach (var option in options)
            {
                etag = await ChangeAsync(PostAsync($"/api/v1/attributes/{attribute}/options", new { code = option }, etag));
            }
        }

        var family = await CreatedAsync(PostAsync("/api/v1/families", new { code = "t_shirts" }));
        foreach (var attribute in new List<string> { "name", "color", "size", "weight" })
        {
            family = await ChangeAsync(PostAsync("/api/v1/families/t_shirts/attributes", new { attribute }, family));
        }

        await ChangeAsync(PutAsync("/api/v1/families/t_shirts/requirements/ecommerce", new { attributes = new List<string> { "name", "color" } }, family));
        await CreatedAsync(PostAsync("/api/v1/family-variants", new { code = "by_size", family = "t_shirts", axes = new List<string> { "size" } }));

        var tree = await CreatedAsync(PostAsync("/api/v1/category-trees", new { code = "web_shop" }));
        tree = await ChangeAsync(PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "clothing" }, tree));
        await ChangeAsync(PostAsync("/api/v1/category-trees/web_shop/categories", new { code = "sale" }, tree));
    }

    private Task<HttpResponseMessage> GetAsync(string path) => Client.GetAsync(new Uri(path, UriKind.Relative), Token);

    private static async Task<string> CreatedAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        await ReadAsync(response, HttpStatusCode.Created);
        return ETagOf(response);
    }

    private static async Task<string> ChangeAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        await ReadAsync(response, HttpStatusCode.OK);
        return ETagOf(response);
    }

    private static List<string> ValuesOf(JsonObject product) => Values(product["values"]);

    /// <summary>
    /// Gets values as text, each as its attribute, scope and value, for example <c>name/sv-SE=Basic</c>.
    /// </summary>
    private static List<string> Values(JsonNode? values) =>
        values!.AsArray()
            .Select(value =>
            {
                var scope = string.Join('/', new[] { value!["locale"], value["channel"] }.Where(part => part is not null).Select(part => part!.GetValue<string>()));
                var typed = value["value"]!.AsObject();
                var text = typed["amount"] is { } amount ? $"{amount} {typed["unit"]}" : typed.Single().Value!.ToString();
                return $"{value["attribute"]}{(scope.Length == 0 ? string.Empty : "/" + scope)}={text}";
            })
            .ToList();

    private static List<string> Skus(JsonObject page) =>
        page["items"]!.AsArray().Select(item => item!["sku"]!.GetValue<string>()).ToList();

    private static List<string> Strings(JsonNode? array) =>
        array!.AsArray().Select(item => item!.GetValue<string>()).ToList();
}
