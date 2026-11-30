using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Channels;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Channels;

/// <summary>
/// The operations on channels. Each one is one unit of work of the request's store.
/// </summary>
internal sealed class ChannelService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("channel", ErrorContextKeys.Channel);

    public async Task<Result<Page<ChannelResponse>>> ListAsync(string? after, int? limit, CancellationToken cancellationToken)
    {
        var pageSize = Paging.Limit(limit);
        if (pageSize.IsFailure)
        {
            return Result.Failure<Page<ChannelResponse>>(pageSize.Errors);
        }

        var channels = await store.ListChannelsAsync(cancellationToken);
        return Result.Success(Paging.Take(
            channels,
            channel => channel.Code.Value,
            after,
            pageSize.Value,
            page => page.Select(ChannelResponse.From).ToList()));
    }

    public async Task<Result<Versioned<Channel>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var channelCode = input.Parse(ChannelCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<Channel>>(input.Errors);
        }

        return Changes.Found(await store.FindChannelAsync(channelCode!, cancellationToken), store.VersionOf, Kind, code);
    }

    public async Task<Result<Versioned<Channel>>> CreateAsync(
        CreateChannelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var code = input.Parse(ChannelCode.Create, request.Code, "code");
        var locales = input.ParseAll(Locale.Create, request.Locales, "locales");
        var labels = input.ParseLabels(request.Labels, "labels");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<Channel>>(input.Errors);
        }

        var created = Channel.Create(code!, locales);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<Channel>>(created.Errors);
        }

        var channel = created.Value;
        var outcome = Labels.SetAll(labels, channel.SetLabel);
        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(channel, cancellationToken);
        }

        return outcome.IsSuccess
            ? Result.Success(new Versioned<Channel>(channel, store.VersionOf(channel)!.Value))
            : Result.Failure<Versioned<Channel>>(outcome.Errors);
    }

    public Task<Result<Versioned<Channel>>> AddLocaleAsync(
        string code,
        string? ifMatch,
        AddLocaleRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var locale = input.Parse(Locale.Create, request.Locale, "locale");
        return ChangeAsync(code, ifMatch, input, channel => channel.AddLocale(locale!), cancellationToken);
    }

    public Task<Result<Versioned<Channel>>> RemoveLocaleAsync(
        string code,
        string locale,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(code, ifMatch, input, channel => channel.RemoveLocale(parsed!), cancellationToken);
    }

    public Task<Result<Versioned<Channel>>> SetLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(code, ifMatch, input, channel => channel.SetLabel(parsed!, request.Text), cancellationToken);
    }

    public Task<Result<Versioned<Channel>>> RemoveLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            channel => Labels.Remove(channel.RemoveLabel(parsed!), Kind.Name, code, parsed!),
            cancellationToken);
    }

    public async Task<Result> DeleteAsync(string code, string? ifMatch, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var channelCode = input.Parse(ChannelCode.Create, code, "code");
        if (input.HasErrors)
        {
            return input.ToResult();
        }

        return await Changes.DeleteAsync(
            await store.FindChannelAsync(channelCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            channel => store.DeleteAsync(channel, cancellationToken));
    }

    private async Task<Result<Versioned<Channel>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<Channel, Result> change,
        CancellationToken cancellationToken)
    {
        var channelCode = input.Parse(ChannelCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<Channel>>(input.Errors);
        }

        return await Changes.ApplyAsync(
            await store.FindChannelAsync(channelCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            change,
            channel => store.SaveAsync(channel, cancellationToken));
    }
}
