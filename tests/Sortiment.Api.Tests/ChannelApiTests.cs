using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace Sortiment.Api.Tests;

public sealed class ChannelApiTests(PostgreSqlServer postgres) : ApiTest(postgres)
{
    private static readonly string[] SwedishOnly = ["sv-SE"];
    private static readonly string[] WithAnEmptyLocale = ["sv-SE", ""];

    [Fact]
    public async Task AChannelIsCreatedChangedAndDeletedAsync()
    {
        var created = await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = SwedishOnly, labels = new Dictionary<string, string> { ["sv-SE"] = "Webbutik" } });
        var channel = await ReadAsync(created, HttpStatusCode.Created);
        created.Headers.Location!.ToString().ShouldBe("/api/v1/channels/ecommerce");
        channel["code"]!.GetValue<string>().ShouldBe("ecommerce");
        channel["labels"]!["sv-SE"]!.GetValue<string>().ShouldBe("Webbutik");

        var fetched = await Client.GetAsync(new Uri("/api/v1/channels/ecommerce", UriKind.Relative), Token);
        (await ReadAsync(fetched, HttpStatusCode.OK))["id"]!.GetValue<Guid>().ShouldBe(channel["id"]!.GetValue<Guid>());
        ETagOf(fetched).ShouldBe(ETagOf(created));

        var withLocale = await PostAsync("/api/v1/channels/ecommerce/locales", new { locale = "en-GB" }, ETagOf(fetched));
        (await ReadAsync(withLocale, HttpStatusCode.OK))["locales"]!.AsArray().Select(locale => locale!.GetValue<string>()).ShouldBe(["sv-SE", "en-GB"]);
        ETagOf(withLocale).ShouldNotBe(ETagOf(fetched));

        var unlabeled = await DeleteAsync("/api/v1/channels/ecommerce/labels/sv-SE", ETagOf(withLocale));
        (await ReadAsync(unlabeled, HttpStatusCode.OK))["labels"]!.AsObject().Count.ShouldBe(0);

        (await DeleteAsync("/api/v1/channels/ecommerce", ETagOf(unlabeled))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var gone = await Client.GetAsync(new Uri("/api/v1/channels/ecommerce", UriKind.Relative), Token);
        Codes(await ProblemAsync(gone, HttpStatusCode.NotFound)).ShouldBe(["request.not_found"]);
    }

    [Fact]
    public async Task ChangesNeedTheCurrentVersionAsync()
    {
        var created = await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = SwedishOnly });
        var etag = ETagOf(created);
        var change = new { locale = "en-GB" };

        Codes(await ProblemAsync(await PostAsync("/api/v1/channels/ecommerce/locales", change), HttpStatusCode.PreconditionRequired))
            .ShouldBe(["request.precondition_required"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/channels/ecommerce/locales", change, "\"1\""), HttpStatusCode.PreconditionFailed))
            .ShouldBe(["request.precondition_failed"]);
        Codes(await ProblemAsync(await PostAsync("/api/v1/channels/ecommerce/locales", change, $"W/{etag}"), HttpStatusCode.PreconditionFailed))
            .ShouldBe(["request.precondition_failed"]);
        (await PostAsync("/api/v1/channels/ecommerce/locales", change, $"\"1\", {etag}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        Codes(await ProblemAsync(await DeleteAsync("/api/v1/channels/ecommerce", etag), HttpStatusCode.PreconditionFailed))
            .ShouldBe(["request.precondition_failed"]);
        (await DeleteAsync("/api/v1/channels/ecommerce", "*")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task InvalidCodesAndLocalesAreBadRequestsThatNameTheirFieldsAsync()
    {
        var response = await PostAsync("/api/v1/channels", new { code = "Web Shop", locales = WithAnEmptyLocale });

        var errors = await ProblemAsync(response, HttpStatusCode.BadRequest);
        Codes(errors).ShouldBe(["code.invalid_characters", "locale.empty"]);
        errors.Select(error => error["context"]!["field"]!.GetValue<string>()).ShouldBe(["code", "locales[1]"]);
    }

    [Fact]
    public async Task ARequestThatIsNotJsonIsABadRequestAsync()
    {
        using var content = new StringContent("{ \"code\": ", Encoding.UTF8, "application/json");

        var response = await Client.PostAsync(new Uri("/api/v1/channels", UriKind.Relative), content, Token);

        var error = (await ProblemAsync(response, HttpStatusCode.BadRequest)).ShouldHaveSingleItem();
        error["code"]!.GetValue<string>().ShouldBe("request.malformed");
        error["message"]!.GetValue<string>().ShouldContain("valid JSON");
    }

    [Fact]
    public async Task BrokenDomainRulesAreUnprocessableAsync()
    {
        var withoutLocales = await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = Array.Empty<string>() });
        Codes(await ProblemAsync(withoutLocales, HttpStatusCode.UnprocessableEntity)).ShouldBe(["channel.locale_required"]);

        var created = await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = SwedishOnly });
        var twice = await PostAsync("/api/v1/channels/ecommerce/locales", new { locale = "sv-SE" }, ETagOf(created));
        var error = (await ProblemAsync(twice, HttpStatusCode.UnprocessableEntity)).ShouldHaveSingleItem();
        error["code"]!.GetValue<string>().ShouldBe("channel.locale_already_active");
        error["context"]!["locale"]!.GetValue<string>().ShouldBe("sv-SE");
    }

    [Fact]
    public async Task ATakenCodeIsAConflictAsync()
    {
        var channel = new { code = "ecommerce", locales = SwedishOnly };
        (await PostAsync("/api/v1/channels", channel)).StatusCode.ShouldBe(HttpStatusCode.Created);

        Codes(await ProblemAsync(await PostAsync("/api/v1/channels", channel), HttpStatusCode.Conflict)).ShouldBe(["storage.code_taken"]);
    }

    [Fact]
    public async Task ChannelsArePagedByCodeAsync()
    {
        foreach (var code in new[] { "print", "app", "ecommerce" })
        {
            (await PostAsync("/api/v1/channels", new { code, locales = SwedishOnly })).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var first = await ReadAsync(await Client.GetAsync(new Uri("/api/v1/channels?limit=2", UriKind.Relative), Token), HttpStatusCode.OK);
        CodesOf(first).ShouldBe(["app", "ecommerce"]);
        first["next"]!.GetValue<string>().ShouldBe("ecommerce");

        var last = await ReadAsync(await Client.GetAsync(new Uri("/api/v1/channels?limit=2&after=ecommerce", UriKind.Relative), Token), HttpStatusCode.OK);
        CodesOf(last).ShouldBe(["print"]);
        last.ContainsKey("next").ShouldBeFalse();

        var tooMany = await Client.GetAsync(new Uri("/api/v1/channels?limit=101", UriKind.Relative), Token);
        Codes(await ProblemAsync(tooMany, HttpStatusCode.BadRequest)).ShouldBe(["request.malformed"]);
    }

    [Fact]
    public async Task ResponsesUseCamelCaseAndLeaveOutNothingRequiredAsync()
    {
        await PostAsync("/api/v1/channels", new { code = "ecommerce", locales = SwedishOnly });

        var channel = await Client.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/v1/channels/ecommerce", UriKind.Relative), Token);

        channel!.Keys.ShouldBe(["id", "code", "locales", "labels"]);
    }

    private static List<string> CodesOf(System.Text.Json.Nodes.JsonObject page) =>
        page["items"]!.AsArray().Select(item => item!["code"]!.GetValue<string>()).ToList();
}
