using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Attributes;
using Sortiment.Core.Channels;
using Sortiment.Core.Families;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Families;

/// <summary>
/// The operations on families. Each one is one unit of work of the request's store.
/// </summary>
internal sealed class FamilyService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("family", ErrorContextKeys.Family);

    public async Task<Result<Page<FamilyResponse>>> ListAsync(string? after, int? limit, CancellationToken cancellationToken)
    {
        var pageSize = Paging.Limit(limit);
        if (pageSize.IsFailure)
        {
            return Result.Failure<Page<FamilyResponse>>(pageSize.Errors);
        }

        var families = await store.ListFamiliesAsync(cancellationToken);
        var codes = await CodeBook.LoadAsync(store, cancellationToken);
        return Result.Success(Paging.Take(
            families,
            family => family.Code.Value,
            after,
            pageSize.Value,
            page => page.Select(family => FamilyResponse.From(family, codes)).ToList()));
    }

    public async Task<Result<Versioned<FamilyResponse>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var familyCode = input.Parse(FamilyCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyResponse>>(input.Errors);
        }

        var found = Changes.Found(await store.FindFamilyAsync(familyCode!, cancellationToken), store.VersionOf, Kind, code);
        return await RespondAsync(found, cancellationToken);
    }

    public async Task<Result<Versioned<FamilyResponse>>> CreateAsync(
        CreateFamilyRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var code = input.Parse(FamilyCode.Create, request.Code, "code");
        var labels = input.ParseLabels(request.Labels, "labels");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyResponse>>(input.Errors);
        }

        var created = Family.Create(code!);
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<FamilyResponse>>(created.Errors);
        }

        var family = created.Value;
        var outcome = Labels.SetAll(labels, family.SetLabel);
        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(family, cancellationToken);
        }

        return outcome.IsSuccess
            ? await RespondAsync(
                Result.Success(new Versioned<Family>(family, store.VersionOf(family)!.Value)),
                cancellationToken)
            : Result.Failure<Versioned<FamilyResponse>>(outcome.Errors);
    }

    public Task<Result<Versioned<FamilyResponse>>> AddAttributeAsync(
        string code,
        string? ifMatch,
        AddFamilyAttributeRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var attributeCode = input.Parse(AttributeCode.Create, request.Attribute, "attribute");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            async family =>
            {
                var attribute = await store.FindAttributeAsync(attributeCode!, cancellationToken);
                return attribute is null
                    ? Result.Failure(ApiErrors.UnknownReference("attribute", "attribute", attributeCode!.Value))
                    : family.AddAttribute(attribute);
            },
            cancellationToken);
    }

    /// <summary>
    /// Removes an attribute from a family. An attribute that is an axis of one of the family's variants cannot be
    /// removed, because the variants could no longer be told apart (ADR 0015). Values of the attribute stay on the
    /// products until they are cleaned up; validation reports them (ADR 0022).
    /// </summary>
    public Task<Result<Versioned<FamilyResponse>>> RemoveAttributeAsync(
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
            async family =>
            {
                var definition = await store.FindAttributeAsync(attributeCode!, cancellationToken);
                if (definition is null)
                {
                    return Result.Failure(ApiErrors.NotFound("attribute", ErrorContextKeys.Attribute, attribute));
                }

                var variants = await store.ListFamilyVariantsAsync(family.Id, cancellationToken);
                var errors = variants
                    .Where(variant => variant.IsAxis(definition.Id))
                    .Select(variant => FamilyRules.AttributeIsAxis(family.Code, definition.Code, variant.Code))
                    .ToList();
                return errors.Count > 0 ? Result.Failure(errors) : family.RemoveAttribute(definition.Id);
            },
            cancellationToken);
    }

    public async Task<Result<Versioned<FamilyResponse>>> SetRequirementsAsync(
        string code,
        string channel,
        string? ifMatch,
        SetRequirementsRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var channelCode = input.Parse(ChannelCode.Create, channel, "channel");
        var attributeCodes = input.ParseAll(AttributeCode.Create, request.Attributes, "attributes");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyResponse>>(input.Errors);
        }

        var target = await store.FindChannelAsync(channelCode!, cancellationToken);
        if (target is null)
        {
            return Result.Failure<Versioned<FamilyResponse>>(
                ApiErrors.NotFound("channel", ErrorContextKeys.Channel, channel));
        }

        return await ChangeAsync(
            code,
            ifMatch,
            input,
            async family =>
            {
                var errors = new List<ResultError>();
                var required = new List<AttributeDefinition>();
                for (var index = 0; index < attributeCodes.Count; index++)
                {
                    var attribute = await store.FindAttributeAsync(attributeCodes[index], cancellationToken);
                    if (attribute is null)
                    {
                        errors.Add(ApiErrors.UnknownReference($"attributes[{index}]", "attribute", attributeCodes[index].Value));
                    }
                    else
                    {
                        required.Add(attribute);
                    }
                }

                if (errors.Count > 0)
                {
                    return Result.Failure(errors);
                }

                foreach (var attribute in family.RequiredAttributes(target.Id))
                {
                    family.UnrequireAttribute(attribute, target.Id);
                }

                errors.AddRange(required.SelectMany(attribute => family.RequireAttribute(attribute, target.Id).Errors));
                return errors.Count > 0 ? Result.Failure(errors) : Result.Success();
            },
            cancellationToken);
    }

    public Task<Result<Versioned<FamilyResponse>>> SetLabelAsync(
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
            family => Task.FromResult(family.SetLabel(parsed!, request.Text)),
            cancellationToken);
    }

    public Task<Result<Versioned<FamilyResponse>>> RemoveLabelAsync(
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
            family => Task.FromResult(Labels.Remove(family.RemoveLabel(parsed!), Kind.Name, code, parsed!)),
            cancellationToken);
    }

    public async Task<Result> DeleteAsync(string code, string? ifMatch, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var familyCode = input.Parse(FamilyCode.Create, code, "code");
        if (input.HasErrors)
        {
            return input.ToResult();
        }

        return await Changes.DeleteAsync(
            await store.FindFamilyAsync(familyCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            family => store.DeleteAsync(family, cancellationToken));
    }

    private async Task<Result<Versioned<FamilyResponse>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<Family, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        var familyCode = input.Parse(FamilyCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<FamilyResponse>>(input.Errors);
        }

        var changed = await Changes.ApplyAsync(
            await store.FindFamilyAsync(familyCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            change,
            family => store.SaveAsync(family, cancellationToken));
        return await RespondAsync(changed, cancellationToken);
    }

    private async Task<Result<Versioned<FamilyResponse>>> RespondAsync(
        Result<Versioned<Family>> result,
        CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            return Result.Failure<Versioned<FamilyResponse>>(result.Errors);
        }

        var codes = await CodeBook.LoadAsync(store, cancellationToken);
        return Result.Success(new Versioned<FamilyResponse>(
            FamilyResponse.From(result.Value.Value, codes),
            result.Value.Version));
    }
}
