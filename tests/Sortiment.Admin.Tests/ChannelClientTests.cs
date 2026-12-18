using Sortiment.Admin.Api;

namespace Sortiment.Admin.Tests;

public sealed class ChannelClientTests(PostgreSqlServer postgres) : ClientTest(postgres)
{
    [Fact]
    public async Task AChannelIsCreatedChangedAndDeletedAsync()
    {
        var created = await Api.CreateChannelAsync(new NewChannel("ecommerce", ["sv-SE"], new Dictionary<string, string> { ["sv-SE"] = "Webbshop" }), Token);
        created.IsSuccess.ShouldBeTrue();
        created.Status.ShouldBe(201);
        created.Value.Value.Code.ShouldBe("ecommerce");
        created.Value.Value.Id.ShouldNotBe(Guid.Empty);

        var withLocale = await Api.AddChannelLocaleAsync(created.Value, "en-GB", Token);
        withLocale.Value!.Value.Locales.ShouldBe(["sv-SE", "en-GB"]);
        withLocale.Value.ETag.ShouldNotBe(created.Value.ETag);

        var labelled = await Api.SetChannelLabelAsync(withLocale.Value, "en-GB", "Web shop", Token);
        labelled.Value!.Value.Labels.ShouldBe(new Dictionary<string, string> { ["en-GB"] = "Web shop", ["sv-SE"] = "Webbshop" }, ignoreOrder: true);

        var unlabelled = await Api.RemoveChannelLabelAsync(labelled.Value, "sv-SE", Token);
        unlabelled.Value!.Value.Labels.Keys.ShouldBe(["en-GB"]);

        var withoutLocale = await Api.RemoveChannelLocaleAsync(unlabelled.Value, "sv-SE", Token);
        withoutLocale.Value!.Value.Locales.ShouldBe(["en-GB"]);

        var read = await Api.GetChannelAsync("ecommerce", Token);
        read.Value!.ETag.ShouldBe(withoutLocale.Value.ETag);
        read.Value.Value.Locales.ShouldBe(["en-GB"]);

        var deleted = await Api.DeleteChannelAsync(read.Value, Token);
        deleted.IsSuccess.ShouldBeTrue();
        deleted.Status.ShouldBe(204);
        (await Api.GetChannelAsync("ecommerce", Token)).IsNotFound.ShouldBeTrue();
    }

    [Fact]
    public async Task AChangeToAStaleVersionIsReportedAsStaleAsync()
    {
        var stale = (await Api.CreateChannelAsync(new NewChannel("ecommerce", ["sv-SE"]), Token)).Value!;
        (await Api.AddChannelLocaleAsync(stale, "en-GB", Token)).IsSuccess.ShouldBeTrue();

        var result = await Api.AddChannelLocaleAsync(stale, "de-DE", Token);

        result.IsSuccess.ShouldBeFalse();
        result.IsStale.ShouldBeTrue();
        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("request.precondition_failed");
    }

    [Fact]
    public async Task ErrorsNameTheFieldsTheyAreAboutAsync()
    {
        var result = await Api.CreateChannelAsync(new NewChannel("Web Shop", ["sv-SE", "not a locale"]), Token);

        result.Status.ShouldBe(400);
        result.Errors.Select(error => error.Field).ShouldBe(["code", "locales[1]"], ignoreOrder: true);
        result.Errors.ShouldAllBe(error => error.Message.Length > 0);
    }

    [Fact]
    public async Task ATakenCodeIsAConflictAsync()
    {
        (await Api.CreateChannelAsync(new NewChannel("ecommerce", ["sv-SE"]), Token)).IsSuccess.ShouldBeTrue();

        var result = await Api.CreateChannelAsync(new NewChannel("ecommerce", ["sv-SE"]), Token);

        result.Status.ShouldBe(409);
        result.Errors.ShouldHaveSingleItem().Code.ShouldEndWith("_taken");
    }

    [Fact]
    public async Task ChannelsAreListedInPagesAsync()
    {
        foreach (var code in new[] { "c", "a", "b" })
        {
            (await Api.CreateChannelAsync(new NewChannel(code, ["sv-SE"]), Token)).IsSuccess.ShouldBeTrue();
        }

        var first = (await Api.ListChannelsAsync(limit: 2, cancellationToken: Token)).Value!;
        var second = (await Api.ListChannelsAsync(after: first.Next, limit: 2, cancellationToken: Token)).Value!;

        first.Items.Select(channel => channel.Code).ShouldBe(["a", "b"]);
        first.Next.ShouldBe("b");
        second.Items.Select(channel => channel.Code).ShouldBe(["c"]);
        second.Next.ShouldBeNull();
    }

    [Fact]
    public async Task EveryChannelIsListedAcrossPagesAsync()
    {
        var codes = Enumerable.Range(0, 101).Select(number => $"channel_{number:D3}").ToList();
        foreach (var code in codes)
        {
            (await Api.CreateChannelAsync(new NewChannel(code, ["sv-SE"]), Token)).IsSuccess.ShouldBeTrue();
        }

        var all = await Api.ListAllChannelsAsync(Token);

        all.IsSuccess.ShouldBeTrue();
        all.Value.Select(channel => channel.Code).ShouldBe(codes);
    }

    [Fact]
    public async Task CodesInPathsAreEscapedAsync()
    {
        var result = await Api.GetChannelAsync("../attributes", Token);

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBeOneOf(400, 404);
    }
}
