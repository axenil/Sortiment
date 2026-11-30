using Microsoft.AspNetCore.Mvc;
using Sortiment.Api.Http;

namespace Sortiment.Api.Attributes;

/// <summary>
/// The attribute endpoints under <c>/api/v1/attributes</c>.
/// </summary>
internal static class AttributeEndpoints
{
    public static void MapAttributes(this IEndpointRouteBuilder api)
    {
        var attributes = api.MapGroup("/attributes").WithTags("Attributes");

        attributes.MapGet(
                "/",
                async (AttributeService service, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(after, limit, cancellationToken)))
            .WithName("ListAttributes")
            .WithSummary("Lists attributes by code.")
            .Produces<Page<AttributeResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest);

        attributes.MapPost(
                "/",
                async (AttributeService service, CreateAttributeRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        attribute => $"/api/v1/attributes/{attribute.Code}",
                        attribute => attribute))
            .WithName("CreateAttribute")
            .WithSummary("Creates an attribute.")
            .Produces<AttributeResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        attributes.MapGet(
                "/{code}",
                async (AttributeService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), attribute => attribute))
            .WithName("GetAttribute")
            .WithSummary("Gets an attribute, with its version as the ETag.")
            .Produces<AttributeResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        attributes.MapDelete(
                "/{code}",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.NoContent(await service.DeleteAsync(code, ifMatch, cancellationToken)))
            .WithName("DeleteAttribute")
            .WithSummary("Deletes an attribute that no family uses.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/labels/{locale}",
                async (AttributeService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetLabelAsync(code, locale, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeLabel")
            .WithSummary("Sets an attribute's label in a locale.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapDelete(
                "/{code}/labels/{locale}",
                async (AttributeService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveLabelAsync(code, locale, ifMatch, cancellationToken), attribute => attribute))
            .WithName("RemoveAttributeLabel")
            .WithSummary("Removes an attribute's label in a locale.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/max-length",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, SetMaxLengthRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetMaxLengthAsync(code, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeMaxLength")
            .WithSummary("Sets the maximum length of a text, text area or identifier attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/range",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, SetRangeRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetRangeAsync(code, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeRange")
            .WithSummary("Sets the range of a number attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/decimal-places",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, SetDecimalPlacesRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetDecimalPlacesAsync(code, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeDecimalPlaces")
            .WithSummary("Sets the maximum number of decimal places of a number attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/max-count",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, SetMaxCountRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetMaxCountAsync(code, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeMaxCount")
            .WithSummary("Sets the maximum number of assets in a value of an asset collection attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPost(
                "/{code}/options",
                async (AttributeService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, AddOptionRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddOptionAsync(code, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("AddAttributeOption")
            .WithSummary("Adds an option to a select attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapDelete(
                "/{code}/options/{option}",
                async (AttributeService service, string code, string option, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveOptionAsync(code, option, ifMatch, cancellationToken), attribute => attribute))
            .WithName("RemoveAttributeOption")
            .WithSummary("Removes an option from a select attribute.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapPut(
                "/{code}/options/{option}/labels/{locale}",
                async (AttributeService service, string code, string option, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetOptionLabelAsync(code, option, locale, ifMatch, request, cancellationToken), attribute => attribute))
            .WithName("SetAttributeOptionLabel")
            .WithSummary("Sets an option's label in a locale.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();

        attributes.MapDelete(
                "/{code}/options/{option}/labels/{locale}",
                async (AttributeService service, string code, string option, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveOptionLabelAsync(code, option, locale, ifMatch, cancellationToken), attribute => attribute))
            .WithName("RemoveAttributeOptionLabel")
            .WithSummary("Removes an option's label in a locale.")
            .Produces<AttributeResponse>()
            .ProducesChangeProblems();
    }
}
