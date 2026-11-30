using System.Net;
using System.Text.Json.Nodes;

namespace Sortiment.Api.Tests;

public sealed class FamilyApiTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    private static readonly string[] SwedishOnly = ["sv-SE"];

    [Fact]
    public async Task AFamilyGetsAttributesAndRequirementsPerChannelAsync()
    {
        await CreateDefinitionsAsync();
        var etag = ETagOf(await PostAsync("/api/v1/families", new { code = "t_shirts", labels = new Dictionary<string, string> { ["sv-SE"] = "T-tröjor" } }));

        etag = await ChangeAsync(PostAsync("/api/v1/families/t_shirts/attributes", new { attribute = "name" }, etag));
        var withColor = await PostAsync("/api/v1/families/t_shirts/attributes", new { attribute = "color" }, etag);
        AttributesOf(await ReadAsync(withColor, HttpStatusCode.OK)).ShouldBe(["name", "color"]);
        etag = ETagOf(withColor);

        Codes(await ProblemAsync(await PostAsync("/api/v1/families/t_shirts/attributes", new { attribute = "name" }, etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["family.attribute_already_in_family"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/families/t_shirts/attributes", new { attribute = "material" }, etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["request.unknown_reference"]);

        var required = await PutAsync("/api/v1/families/t_shirts/requirements/ecommerce", new { attributes = new List<string> { "color", "name" } }, etag);
        RequirementsOf(await ReadAsync(required, HttpStatusCode.OK), "ecommerce").ShouldBe(["name", "color"]);

        var replaced = await PutAsync("/api/v1/families/t_shirts/requirements/ecommerce", new { attributes = new List<string> { "color" } }, ETagOf(required));
        RequirementsOf(await ReadAsync(replaced, HttpStatusCode.OK), "ecommerce").ShouldBe(["color"]);
        etag = ETagOf(replaced);

        Codes(await ProblemAsync(await PutAsync("/api/v1/families/t_shirts/requirements/print", new { attributes = Array.Empty<string>() }, etag), HttpStatusCode.NotFound))
            .ShouldBe(["request.not_found"]);
        Codes(await ProblemAsync(await PutAsync("/api/v1/families/t_shirts/requirements/ecommerce", new { attributes = new List<string> { "size" } }, etag), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["family.attribute_not_in_family"]);

        var removed = await DeleteAsync("/api/v1/families/t_shirts/attributes/color", etag);
        var family = await ReadAsync(removed, HttpStatusCode.OK);
        AttributesOf(family).ShouldBe(["name"]);
        family["requirements"]!.AsObject().Count.ShouldBe(0);
        family["labels"]!["sv-SE"]!.GetValue<string>().ShouldBe("T-tröjor");
    }

    [Fact]
    public async Task FamilyVariantsVaryByTheirAxesAsync()
    {
        await CreateDefinitionsAsync();
        await CreateTShirtsAsync("name", "color", "size");

        var created = await PostAsync("/api/v1/family-variants", new { code = "by_color", family = "t_shirts", axes = new List<string> { "color" }, variantAttributes = new List<string> { "size" } });
        var variant = await ReadAsync(created, HttpStatusCode.Created);
        created.Headers.Location!.ToString().ShouldBe("/api/v1/family-variants/by_color");
        variant["family"]!.GetValue<string>().ShouldBe("t_shirts");
        Strings(variant["axes"]).ShouldBe(["color"]);
        Strings(variant["variantAttributes"]).ShouldBe(["color", "size"]);

        var listed = await ReadAsync(await Client.GetAsync(new Uri("/api/v1/families/t_shirts/variants", UriKind.Relative), Token), HttpStatusCode.OK);
        listed["items"]!.AsArray().Select(item => item!["code"]!.GetValue<string>()).ShouldBe(["by_color"]);

        var family = await Client.GetAsync(new Uri("/api/v1/families/t_shirts", UriKind.Relative), Token);
        var axisRemoval = await DeleteAsync("/api/v1/families/t_shirts/attributes/color", ETagOf(family));
        var error = (await ProblemAsync(axisRemoval, HttpStatusCode.UnprocessableEntity)).ShouldHaveSingleItem();
        error["code"]!.GetValue<string>().ShouldBe("family.attribute_is_axis");
        error["context"]!["family_variant"]!.GetValue<string>().ShouldBe("by_color");

        var withoutSize = await DeleteAsync("/api/v1/family-variants/by_color/attributes/size", ETagOf(created));
        Strings((await ReadAsync(withoutSize, HttpStatusCode.OK))["variantAttributes"]).ShouldBe(["color"]);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/family-variants/by_color/attributes/color", ETagOf(withoutSize)), HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["family_variant.axis_cannot_be_removed"]);
        var withName = await PostAsync("/api/v1/family-variants/by_color/attributes", new { attribute = "name" }, ETagOf(withoutSize));
        Strings((await ReadAsync(withName, HttpStatusCode.OK))["variantAttributes"]).ShouldBe(["color", "name"]);

        Codes(await ProblemAsync(await DeleteAsync("/api/v1/families/t_shirts", "*"), HttpStatusCode.Conflict)).ShouldBe(["storage.in_use"]);
        (await DeleteAsync("/api/v1/family-variants/by_color", ETagOf(withName))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DeleteAsync("/api/v1/families/t_shirts", "*")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task AFamilyVariantNeedsValidAxesOfAStoredFamilyAsync()
    {
        await CreateDefinitionsAsync();
        await CreateTShirtsAsync("name", "color");

        var textAxis = await PostAsync("/api/v1/family-variants", new { code = "by_name", family = "t_shirts", axes = new List<string> { "name" } });
        Codes(await ProblemAsync(textAxis, HttpStatusCode.UnprocessableEntity)).ShouldBe(["family_variant.invalid_axis_type"]);

        var unknownFamily = await PostAsync("/api/v1/family-variants", new { code = "by_color", family = "hoodies", axes = new List<string> { "color" } });
        Codes(await ProblemAsync(unknownFamily, HttpStatusCode.UnprocessableEntity)).ShouldBe(["request.unknown_reference"]);

        var noAxes = await PostAsync("/api/v1/family-variants", new { code = "by_color", family = "t_shirts" });
        var error = (await ProblemAsync(noAxes, HttpStatusCode.BadRequest)).ShouldHaveSingleItem();
        error["context"]!["field"]!.GetValue<string>().ShouldBe("axes");

        var missingList = await Client.GetAsync(new Uri("/api/v1/families/hoodies/variants", UriKind.Relative), Token);
        Codes(await ProblemAsync(missingList, HttpStatusCode.NotFound)).ShouldBe(["request.not_found"]);
    }

    [Fact]
    public async Task FamiliesArePagedByCodeAsync()
    {
        foreach (var code in new List<string> { "shoes", "hoodies", "t_shirts" })
        {
            (await PostAsync("/api/v1/families", new { code })).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var page = await ReadAsync(await Client.GetAsync(new Uri("/api/v1/families?limit=2", UriKind.Relative), Token), HttpStatusCode.OK);

        page["items"]!.AsArray().Select(item => item!["code"]!.GetValue<string>()).ShouldBe(["hoodies", "shoes"]);
        page["next"]!.GetValue<string>().ShouldBe("shoes");
    }

    private static List<string> AttributesOf(JsonObject family) => Strings(family["attributes"]);

    private static List<string> RequirementsOf(JsonObject family, string channel) => Strings(family["requirements"]![channel]);

    private static List<string> Strings(JsonNode? array) => array!.AsArray().Select(item => item!.GetValue<string>()).ToList();

    private async Task CreateDefinitionsAsync()
    {
        (await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = SwedishOnly })).StatusCode.ShouldBe(HttpStatusCode.Created);
        foreach (var (code, type) in new[] { ("name", "text"), ("color", "single_select"), ("size", "single_select") })
        {
            (await PostAsync("/api/v1/attributes", new { code, type })).StatusCode.ShouldBe(HttpStatusCode.Created);
        }
    }

    private async Task CreateTShirtsAsync(params string[] attributes)
    {
        var etag = ETagOf(await PostAsync("/api/v1/families", new { code = "t_shirts" }));
        foreach (var attribute in attributes)
        {
            etag = await ChangeAsync(PostAsync("/api/v1/families/t_shirts/attributes", new { attribute }, etag));
        }
    }

    private static async Task<string> ChangeAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        await ReadAsync(response, HttpStatusCode.OK);
        return ETagOf(response);
    }
}
