using System.Net;
using Sortiment.Core.Attributes;
using Sortiment.Core.Families;
using Sortiment.Testing;

namespace Sortiment.Api.Tests;

public sealed class AttributeApiTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task SelectAttributesManageTheirOptionsAsync()
    {
        var created = await PostAsync("/api/v1/attributes", new { code = "color", type = "single_select", localizable = false });
        var attribute = await ReadAsync(created, HttpStatusCode.Created);
        attribute["type"]!.GetValue<string>().ShouldBe("single_select");
        attribute["options"]!.AsArray().Count.ShouldBe(0);

        var withRed = await PostAsync("/api/v1/attributes/color/options", new { code = "red", labels = new Dictionary<string, string> { ["sv-SE"] = "Röd" } }, ETagOf(created));
        var red = (await ReadAsync(withRed, HttpStatusCode.OK))["options"]!.AsArray().ShouldHaveSingleItem()!;
        red["code"]!.GetValue<string>().ShouldBe("red");
        red["labels"]!["sv-SE"]!.GetValue<string>().ShouldBe("Röd");

        var again = await PostAsync("/api/v1/attributes/color/options", new { code = "red" }, ETagOf(withRed));
        Codes(await ProblemAsync(again, HttpStatusCode.UnprocessableEntity)).ShouldBe(["attribute.option_already_exists"]);

        var labeled = await PutAsync("/api/v1/attributes/color/options/red/labels/en-GB", new { text = "Red" }, ETagOf(withRed));
        (await ReadAsync(labeled, HttpStatusCode.OK))["options"]![0]!["labels"]!["en-GB"]!.GetValue<string>().ShouldBe("Red");

        var noLabel = await DeleteAsync("/api/v1/attributes/color/options/red/labels/de-DE", ETagOf(labeled));
        Codes(await ProblemAsync(noLabel, HttpStatusCode.NotFound)).ShouldBe(["request.not_found"]);

        var noOption = await DeleteAsync("/api/v1/attributes/color/options/blue", ETagOf(labeled));
        Codes(await ProblemAsync(noOption, HttpStatusCode.NotFound)).ShouldBe(["attribute.option_not_found"]);

        var removed = await DeleteAsync("/api/v1/attributes/color/options/red", ETagOf(labeled));
        (await ReadAsync(removed, HttpStatusCode.OK))["options"]!.AsArray().Count.ShouldBe(0);
    }

    [Fact]
    public async Task SettingsMustMatchTheAttributeTypeAsync()
    {
        var name = await PostAsync("/api/v1/attributes", new { code = "name", type = "text", localizable = true });
        var limited = await PutAsync("/api/v1/attributes/name/max-length", new { maxLength = 150 }, ETagOf(name));
        var text = await ReadAsync(limited, HttpStatusCode.OK);
        text["maxLength"]!.GetValue<int>().ShouldBe(150);
        text["localizable"]!.GetValue<bool>().ShouldBeTrue();

        var organic = await PostAsync("/api/v1/attributes", new { code = "organic", type = "boolean" });
        var notSupported = await PutAsync("/api/v1/attributes/organic/max-length", new { maxLength = 10 }, ETagOf(organic));
        Codes(await ProblemAsync(notSupported, HttpStatusCode.UnprocessableEntity)).ShouldBe(["request.setting_not_supported"]);

        var warranty = await PostAsync("/api/v1/attributes", new { code = "warranty_years", type = "number" });
        var backwards = await PutAsync("/api/v1/attributes/warranty_years/range", new { minValue = 10, maxValue = 1 }, ETagOf(warranty));
        Codes(await ProblemAsync(backwards, HttpStatusCode.UnprocessableEntity)).ShouldBe(["attribute.invalid_range"]);
        var ranged = await PutAsync("/api/v1/attributes/warranty_years/range", new { minValue = 0, maxValue = 10.5m }, ETagOf(warranty));
        (await ReadAsync(ranged, HttpStatusCode.OK))["maxValue"]!.GetValue<decimal>().ShouldBe(10.5m);
    }

    [Fact]
    public async Task MeasurementAttributesNameAKnownFamilyAsync()
    {
        var weight = await PostAsync("/api/v1/attributes", new { code = "weight", type = "measurement", measurementFamily = "weight" });
        (await ReadAsync(weight, HttpStatusCode.Created))["measurementFamily"]!.GetValue<string>().ShouldBe("weight");

        var unknown = await PostAsync("/api/v1/attributes", new { code = "speed", type = "measurement", measurementFamily = "speed" });
        Codes(await ProblemAsync(unknown, HttpStatusCode.UnprocessableEntity)).ShouldBe(["request.unknown_reference"]);

        var missing = await PostAsync("/api/v1/attributes", new { code = "length", type = "measurement" });
        Codes(await ProblemAsync(missing, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);

        var misplaced = await PostAsync("/api/v1/attributes", new { code = "name", type = "text", measurementFamily = "weight" });
        Codes(await ProblemAsync(misplaced, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);
    }

    [Fact]
    public async Task AnUnknownTypeIsABadRequestAsync()
    {
        foreach (var type in new object[] { "colour", 6 })
        {
            var response = await PostAsync("/api/v1/attributes", new { code = "color", type });

            Codes(await ProblemAsync(response, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);
        }
    }

    [Fact]
    public async Task IdentifiersCannotBeScopedAsync()
    {
        var response = await PostAsync("/api/v1/attributes", new { code = "gtin", type = "identifier", localizable = true, scopable = true });

        Codes(await ProblemAsync(response, HttpStatusCode.UnprocessableEntity))
            .ShouldBe(["attribute.identifier_cannot_be_localizable", "attribute.identifier_cannot_be_scopable"]);
    }

    [Fact]
    public async Task AnAttributeThatAFamilyUsesCannotBeDeletedAsync()
    {
        var created = await PostAsync("/api/v1/attributes", new { code = "name", type = "text" });
        await WithStoreAsync(async store =>
        {
            var family = Family.Create(FamilyCode.Parse("t_shirts")).Value;
            family.AddAttribute((await store.FindAttributeAsync(AttributeCode.Parse("name"), Token))!).ShouldSucceed();
            (await store.SaveAsync(family, Token)).ShouldSucceed();
        });

        var response = await DeleteAsync("/api/v1/attributes/name", ETagOf(created));

        Codes(await ProblemAsync(response, HttpStatusCode.Conflict)).ShouldBe(["storage.in_use"]);
    }

    [Fact]
    public async Task AttributesArePagedByCodeAsync()
    {
        foreach (var code in new[] { "weight", "color", "name" })
        {
            (await PostAsync("/api/v1/attributes", new { code, type = "text" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var page = await ReadAsync(await Client.GetAsync(new Uri("/api/v1/attributes?limit=2&after=color", UriKind.Relative), Token), HttpStatusCode.OK);

        page["items"]!.AsArray().Select(item => item!["code"]!.GetValue<string>()).ShouldBe(["name", "weight"]);
        page.ContainsKey("next").ShouldBeFalse();
    }
}
