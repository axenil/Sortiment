using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Families;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Families;

/// <summary>
/// The operations on family variants. Each one is one unit of work of the request's store.
/// </summary>
/// <remarks>
/// Changing the variant attributes does not move the values that product models and variants already have. Until a
/// background job does, validation reports values at the wrong level, and effective values ignore them (ADR 0018,
/// ADR 0022).
/// </remarks>
internal sealed class FamilyVariantService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("family variant", ErrorContextKeys.FamilyVariant);

    public async Task<Result<Page<FamilyVariantResponse>>> ListAsync(
        string family,
        string? after,
        int? limit,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var familyCode = input.Parse(FamilyCode.Create, family, "family");
        var pageSize = Paging.Limit(limit);
        if (pageSize.IsFailure)
        {
            input.Add(pageSize.Errors[0]);
        }

        if (input.HasErrors)
        {
            return Result.Failure<Page<FamilyVariantResponse>>(input.Errors);
        }

        var owner = await store.FindFamilyAsync(familyCode!, cancellationToken);
        if (owner is null)
        {
            return Result.Failure<Page<FamilyVariantResponse>>(
                ApiErrors.NotFound("family", ErrorContextKeys.Family, family));
        }

        var variants = await store.ListFamilyVariantsAsync(owner.Id, cancellationToken);
        var codes = await CodeBook.LoadAsync(store, cancellationToken);
        return Result.Success(Paging.Take(
            variants,
            variant => variant.Code.Value,
            after,
            pageSize.Value,
            page => page.Select(variant => FamilyVariantResponse.From(variant, owner.Code.Value, codes)).ToList()));
    }

    public async Task<Result<Versioned<FamilyVariantResponse>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var variantCode = input.Parse(FamilyVariantCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(input.Errors);
        }

        var found = Changes.Found(
            await store.FindFamilyVariantAsync(variantCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code);
        return await RespondAsync(found, cancellationToken);
    }

    public async Task<Result<Versioned<FamilyVariantResponse>>> CreateAsync(
        CreateFamilyVariantRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var code = input.Parse(FamilyVariantCode.Create, request.Code, "code");
        var familyCode = input.Parse(FamilyCode.Create, request.Family, "family");
        var axes = input.ParseAll(AttributeCode.Create, request.Axes, "axes");
        var variantAttributes = input.ParseAll(AttributeCode.Create, request.VariantAttributes ?? [], "variantAttributes");
        var labels = input.ParseLabels(request.Labels, "labels");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(input.Errors);
        }

        var schema = await store.FindFamilySchemaAsync(familyCode!, cancellationToken);
        if (schema is null)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(
                ApiErrors.UnknownReference("family", "family", familyCode!.Value));
        }

        var created = FamilyVariant.Create(code!, schema, axes, variantAttributes);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(created.Errors);
        }

        var variant = created.Value;
        var outcome = Labels.SetAll(labels, variant.SetLabel);
        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(variant, cancellationToken);
        }

        return outcome.IsSuccess
            ? await RespondAsync(
                Result.Success(new Versioned<FamilyVariant>(variant, store.VersionOf(variant)!.Value)),
                cancellationToken)
            : Result.Failure<Versioned<FamilyVariantResponse>>(outcome.Errors);
    }

    public Task<Result<Versioned<FamilyVariantResponse>>> AddAttributeAsync(
        string code,
        string? ifMatch,
        AddVariantAttributeRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var attribute = input.Parse(AttributeCode.Create, request.Attribute, "attribute");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            async variant =>
            {
                var schema = await store.FindFamilySchemaAsync(variant.FamilyId, cancellationToken)
                    ?? throw new InvalidOperationException($"The family of family variant '{variant.Code}' is not stored.");
                return variant.AddVariantAttribute(schema, attribute!);
            },
            cancellationToken);
    }

    public Task<Result<Versioned<FamilyVariantResponse>>> RemoveAttributeAsync(
        string code,
        string attribute,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var attributeCode = input.Parse(AttributeCode.Create, attribute, "attribute");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            async variant =>
            {
                var definition = await store.FindAttributeAsync(attributeCode!, cancellationToken);
                return definition is null
                    ? Result.Failure(ApiErrors.NotFound("attribute", ErrorContextKeys.Attribute, attribute))
                    : variant.RemoveVariantAttribute(definition.Id);
            },
            cancellationToken);
    }

    public Task<Result<Versioned<FamilyVariantResponse>>> SetLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            variant => Task.FromResult(variant.SetLabel(parsed!, request.Text)),
            cancellationToken);
    }

    public Task<Result<Versioned<FamilyVariantResponse>>> RemoveLabelAsync(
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
            variant => Task.FromResult(Labels.Remove(variant.RemoveLabel(parsed!), Kind.Name, code, parsed!)),
            cancellationToken);
    }

    public async Task<Result> DeleteAsync(string code, string? ifMatch, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var variantCode = input.Parse(FamilyVariantCode.Create, code, "code");
        if (input.HasErrors)
        {
            return input.ToResult();
        }

        return await Changes.DeleteAsync(
            await store.FindFamilyVariantAsync(variantCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            variant => store.DeleteAsync(variant, cancellationToken));
    }

    private async Task<Result<Versioned<FamilyVariantResponse>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<FamilyVariant, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        var variantCode = input.Parse(FamilyVariantCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(input.Errors);
        }

        var changed = await Changes.ApplyAsync(
            await store.FindFamilyVariantAsync(variantCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            change,
            variant => store.SaveAsync(variant, cancellationToken));
        return await RespondAsync(changed, cancellationToken);
    }

    private async Task<Result<Versioned<FamilyVariantResponse>>> RespondAsync(
        Result<Versioned<FamilyVariant>> result,
        CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            return Result.Failure<Versioned<FamilyVariantResponse>>(result.Errors);
        }

        var variant = result.Value.Value;
        var family = await store.FindFamilyAsync(variant.FamilyId, cancellationToken)
            ?? throw new InvalidOperationException($"The family of family variant '{variant.Code}' is not stored.");
        var codes = await CodeBook.LoadAsync(store, cancellationToken);
        return Result.Success(new Versioned<FamilyVariantResponse>(
            FamilyVariantResponse.From(variant, family.Code.Value, codes),
            result.Value.Version));
    }
}
