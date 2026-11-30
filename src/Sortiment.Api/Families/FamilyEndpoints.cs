using Microsoft.AspNetCore.Mvc;
using Sortiment.Api.Http;

namespace Sortiment.Api.Families;

/// <summary>
/// The family endpoints under <c>/api/v1/families</c> and the family variant endpoints under
/// <c>/api/v1/family-variants</c>.
/// </summary>
internal static class FamilyEndpoints
{
    public static void MapFamilies(this IEndpointRouteBuilder api)
    {
        var families = api.MapGroup("/families").WithTags("Families");

        families.MapGet(
                "/",
                async (FamilyService service, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(after, limit, cancellationToken)))
            .WithName("ListFamilies")
            .WithSummary("Lists families by code.")
            .Produces<Page<FamilyResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest);

        families.MapPost(
                "/",
                async (FamilyService service, CreateFamilyRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        family => $"/api/v1/families/{family.Code}",
                        family => family))
            .WithName("CreateFamily")
            .WithSummary("Creates a family.")
            .Produces<FamilyResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        families.MapGet(
                "/{code}",
                async (FamilyService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), family => family))
            .WithName("GetFamily")
            .WithSummary("Gets a family, with its version as the ETag.")
            .Produces<FamilyResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        families.MapDelete(
                "/{code}",
                async (FamilyService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.NoContent(await service.DeleteAsync(code, ifMatch, cancellationToken)))
            .WithName("DeleteFamily")
            .WithSummary("Deletes a family that has no products and no family variants.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();

        families.MapPost(
                "/{code}/attributes",
                async (FamilyService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, AddFamilyAttributeRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddAttributeAsync(code, ifMatch, request, cancellationToken), family => family))
            .WithName("AddFamilyAttribute")
            .WithSummary("Adds an attribute to the end of a family's attributes.")
            .Produces<FamilyResponse>()
            .ProducesChangeProblems();

        families.MapDelete(
                "/{code}/attributes/{attribute}",
                async (FamilyService service, string code, string attribute, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveAttributeAsync(code, attribute, ifMatch, cancellationToken), family => family))
            .WithName("RemoveFamilyAttribute")
            .WithSummary("Removes an attribute from a family, together with its requirements. An axis of a family variant cannot be removed.")
            .Produces<FamilyResponse>()
            .ProducesChangeProblems();

        families.MapPut(
                "/{code}/requirements/{channel}",
                async (FamilyService service, string code, string channel, [FromHeader(Name = "If-Match")] string? ifMatch, SetRequirementsRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetRequirementsAsync(code, channel, ifMatch, request, cancellationToken), family => family))
            .WithName("SetFamilyRequirements")
            .WithSummary("Sets the attributes a channel requires before a product of the family is complete.")
            .Produces<FamilyResponse>()
            .ProducesChangeProblems();

        families.MapPut(
                "/{code}/labels/{locale}",
                async (FamilyService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetLabelAsync(code, locale, ifMatch, request, cancellationToken), family => family))
            .WithName("SetFamilyLabel")
            .WithSummary("Sets a family's label in a locale.")
            .Produces<FamilyResponse>()
            .ProducesChangeProblems();

        families.MapDelete(
                "/{code}/labels/{locale}",
                async (FamilyService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveLabelAsync(code, locale, ifMatch, cancellationToken), family => family))
            .WithName("RemoveFamilyLabel")
            .WithSummary("Removes a family's label in a locale.")
            .Produces<FamilyResponse>()
            .ProducesChangeProblems();

        families.MapGet(
                "/{code}/variants",
                async (FamilyVariantService service, string code, string? after, int? limit, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.ListAsync(code, after, limit, cancellationToken)))
            .WithName("ListFamilyVariants")
            .WithSummary("Lists a family's variants by code.")
            .Produces<Page<FamilyVariantResponse>>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);
    }

    public static void MapFamilyVariants(this IEndpointRouteBuilder api)
    {
        var variants = api.MapGroup("/family-variants").WithTags("Family variants");

        variants.MapPost(
                "/",
                async (FamilyVariantService service, CreateFamilyVariantRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Created(
                        await service.CreateAsync(request, cancellationToken),
                        variant => $"/api/v1/family-variants/{variant.Code}",
                        variant => variant))
            .WithName("CreateFamilyVariant")
            .WithSummary("Creates a family variant.")
            .Produces<FamilyVariantResponse>(StatusCodes.Status201Created)
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status422UnprocessableEntity);

        variants.MapGet(
                "/{code}",
                async (FamilyVariantService service, string code, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.GetAsync(code, cancellationToken), variant => variant))
            .WithName("GetFamilyVariant")
            .WithSummary("Gets a family variant, with its version as the ETag.")
            .Produces<FamilyVariantResponse>()
            .ProducesApiProblems(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);

        variants.MapDelete(
                "/{code}",
                async (FamilyVariantService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.NoContent(await service.DeleteAsync(code, ifMatch, cancellationToken)))
            .WithName("DeleteFamilyVariant")
            .WithSummary("Deletes a family variant that no product model uses.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();

        variants.MapPost(
                "/{code}/attributes",
                async (FamilyVariantService service, string code, [FromHeader(Name = "If-Match")] string? ifMatch, AddVariantAttributeRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.AddAttributeAsync(code, ifMatch, request, cancellationToken), variant => variant))
            .WithName("AddFamilyVariantAttribute")
            .WithSummary("Makes an attribute of the family a variant attribute.")
            .Produces<FamilyVariantResponse>()
            .ProducesChangeProblems();

        variants.MapDelete(
                "/{code}/attributes/{attribute}",
                async (FamilyVariantService service, string code, string attribute, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveAttributeAsync(code, attribute, ifMatch, cancellationToken), variant => variant))
            .WithName("RemoveFamilyVariantAttribute")
            .WithSummary("Makes a variant attribute a model attribute again. Axes cannot be removed.")
            .Produces<FamilyVariantResponse>()
            .ProducesChangeProblems();

        variants.MapPut(
                "/{code}/labels/{locale}",
                async (FamilyVariantService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, SetLabelRequest request, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.SetLabelAsync(code, locale, ifMatch, request, cancellationToken), variant => variant))
            .WithName("SetFamilyVariantLabel")
            .WithSummary("Sets a family variant's label in a locale.")
            .Produces<FamilyVariantResponse>()
            .ProducesChangeProblems();

        variants.MapDelete(
                "/{code}/labels/{locale}",
                async (FamilyVariantService service, string code, string locale, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
                    ApiResults.Ok(await service.RemoveLabelAsync(code, locale, ifMatch, cancellationToken), variant => variant))
            .WithName("RemoveFamilyVariantLabel")
            .WithSummary("Removes a family variant's label in a locale.")
            .Produces<FamilyVariantResponse>()
            .ProducesChangeProblems();
    }
}
