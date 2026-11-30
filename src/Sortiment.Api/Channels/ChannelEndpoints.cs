using Microsoft.AspNetCore.Mvc;
using Sortiment.Api.Http;

namespace Sortiment.Api.Channels;

/// <summary>
/// The channel endpoints under <c>/api/v1/channels</c>.
/// </summary>
internal static class ChannelEndpoints
{
    public static void MapChannels(this IEndpointRouteBuilder api)
    {
        var channels = api.MapGroup("/channels").WithTags("Channels");

        channels.MapGet(
                "/",
                async (ChannelService service, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(after, limit, cancellationToken)))
            .WithName("ListChannels")
            .WithSummary("Lists channels by code.")
            .Produces<Page<ChannelResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest);

        channels.MapPost(
                "/",
                async (ChannelService service, CreateChannelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        channel => $"/api/v1/channels/{channel.Code}",
                        ChannelResponse.From))
            .WithName("CreateChannel")
            .WithSummary("Creates a channel.")
            .Produces<ChannelResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        channels.MapGet(
                "/{code}",
                async (ChannelService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), ChannelResponse.From))
            .WithName("GetChannel")
            .WithSummary("Gets a channel, with its version as the ETag.")
            .Produces<ChannelResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        channels.MapDelete(
                "/{code}",
                async (
                    ChannelService service,
                    string code,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    CancellationToken cancellationToken) =>
                    ApiResults.NoContent(await service.DeleteAsync(code, ifMatch, cancellationToken)))
            .WithName("DeleteChannel")
            .WithSummary("Deletes a channel that no family requires attributes for.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();

        channels.MapPost(
                "/{code}/locales",
                async (
                    ChannelService service,
                    string code,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    AddLocaleRequest request,
                    CancellationToken cancellationToken) =>
                    ApiResults.Ok(
                        await service.AddLocaleAsync(code, ifMatch, request, cancellationToken),
                        ChannelResponse.From))
            .WithName("AddChannelLocale")
            .WithSummary("Adds a locale to a channel.")
            .Produces<ChannelResponse>()
            .ProducesChangeProblems();

        channels.MapDelete(
                "/{code}/locales/{locale}",
                async (
                    ChannelService service,
                    string code,
                    string locale,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    CancellationToken cancellationToken) =>
                    ApiResults.Ok(
                        await service.RemoveLocaleAsync(code, locale, ifMatch, cancellationToken),
                        ChannelResponse.From))
            .WithName("RemoveChannelLocale")
            .WithSummary("Removes a locale from a channel. A channel keeps at least one locale.")
            .Produces<ChannelResponse>()
            .ProducesChangeProblems();

        channels.MapPut(
                "/{code}/labels/{locale}",
                async (
                    ChannelService service,
                    string code,
                    string locale,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    SetLabelRequest request,
                    CancellationToken cancellationToken) =>
                    ApiResults.Ok(
                        await service.SetLabelAsync(code, locale, ifMatch, request, cancellationToken),
                        ChannelResponse.From))
            .WithName("SetChannelLabel")
            .WithSummary("Sets a channel's label in a locale.")
            .Produces<ChannelResponse>()
            .ProducesChangeProblems();

        channels.MapDelete(
                "/{code}/labels/{locale}",
                async (
                    ChannelService service,
                    string code,
                    string locale,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    CancellationToken cancellationToken) =>
                    ApiResults.Ok(
                        await service.RemoveLabelAsync(code, locale, ifMatch, cancellationToken),
                        ChannelResponse.From))
            .WithName("RemoveChannelLabel")
            .WithSummary("Removes a channel's label in a locale.")
            .Produces<ChannelResponse>()
            .ProducesChangeProblems();
    }
}
