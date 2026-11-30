using Sortiment.Api.Http;
using Sortiment.Core;
using Sortiment.Core.Assets;
using Sortiment.Core.Attributes;
using Sortiment.Core.Measurements;
using Sortiment.Storage.PostgreSql;

namespace Sortiment.Api.Attributes;

/// <summary>
/// The operations on attributes and their options. Each one is one unit of work of the request's store.
/// </summary>
internal sealed class AttributeService(SortimentStore store)
{
    private static readonly ResourceKind Kind = new("attribute", ErrorContextKeys.Attribute);

    public async Task<Result<Page<AttributeResponse>>> ListAsync(
        string? after,
        int? limit,
        CancellationToken cancellationToken)
    {
        var pageSize = Paging.Limit(limit);
        if (pageSize.IsFailure)
        {
            return Result.Failure<Page<AttributeResponse>>(pageSize.Errors);
        }

        var attributes = await store.ListAttributesAsync(cancellationToken);
        var assetFamilies = attributes.Any(attribute => attribute.Settings is AssetCollectionSettings)
            ? (await store.ListAssetFamiliesAsync(cancellationToken)).ToDictionary(family => family.Id, family => family.Code.Value)
            : [];
        return Result.Success(Paging.Take(
            attributes,
            attribute => attribute.Code.Value,
            after,
            pageSize.Value,
            page => page
                .Select(attribute => AttributeResponse.From(attribute, AssetFamilyOf(attribute, assetFamilies.GetValueOrDefault)))
                .ToList()));
    }

    public async Task<Result<Versioned<AttributeResponse>>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var attributeCode = input.Parse(AttributeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<AttributeResponse>>(input.Errors);
        }

        var found = Changes.Found(
            await store.FindAttributeAsync(attributeCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code);
        return await RespondAsync(found, cancellationToken);
    }

    public async Task<Result<Versioned<AttributeResponse>>> CreateAsync(
        CreateAttributeRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var code = input.Parse(AttributeCode.Create, request.Code, "code");
        var labels = input.ParseLabels(request.Labels, "labels");
        var type = request.Type is { } requested ? AttributeTypes.ToDomain(requested) : (AttributeType?)null;
        if (type is null)
        {
            input.Add(ApiErrors.Missing("type"));
        }

        var measurementFamily = MeasurementFamilyOf(input, type, request.MeasurementFamily);
        var assetFamily = await AssetFamilyOfAsync(input, type, request.AssetFamily, cancellationToken);
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<AttributeResponse>>(input.Errors);
        }

        var created = type switch
        {
            AttributeType.Measurement => AttributeDefinition.CreateMeasurement(
                code!,
                measurementFamily!,
                request.Localizable,
                request.Scopable),
            AttributeType.AssetCollection => AttributeDefinition.CreateAssetCollection(
                code!,
                assetFamily!,
                request.Localizable,
                request.Scopable),
            _ => AttributeDefinition.Create(code!, type!.Value, request.Localizable, request.Scopable),
        };
        if (created.IsFailure)
        {
            return Result.Failure<Versioned<AttributeResponse>>(created.Errors);
        }

        var attribute = created.Value;
        var outcome = Labels.SetAll(labels, attribute.SetLabel);
        if (outcome.IsSuccess)
        {
            outcome = await store.SaveAsync(attribute, cancellationToken);
        }

        return outcome.IsSuccess
            ? await RespondAsync(
                Result.Success(new Versioned<AttributeDefinition>(attribute, store.VersionOf(attribute)!.Value)),
                cancellationToken)
            : Result.Failure<Versioned<AttributeResponse>>(outcome.Errors);
    }

    public Task<Result<Versioned<AttributeResponse>>> SetLabelAsync(
        string code,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeAsync(code, ifMatch, input, attribute => attribute.SetLabel(parsed!, request.Text), cancellationToken);
    }

    public Task<Result<Versioned<AttributeResponse>>> RemoveLabelAsync(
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
            attribute => Labels.Remove(attribute.RemoveLabel(parsed!), Kind.Name, code, parsed!),
            cancellationToken);
    }

    public Task<Result<Versioned<AttributeResponse>>> SetMaxLengthAsync(
        string code,
        string? ifMatch,
        SetMaxLengthRequest request,
        CancellationToken cancellationToken) =>
        ChangeSettingsAsync<TextSettings>(
            code,
            ifMatch,
            "maximum length",
            settings => settings.SetMaxLength(request.MaxLength),
            cancellationToken);

    public Task<Result<Versioned<AttributeResponse>>> SetRangeAsync(
        string code,
        string? ifMatch,
        SetRangeRequest request,
        CancellationToken cancellationToken) =>
        ChangeSettingsAsync<NumberSettings>(
            code,
            ifMatch,
            "range",
            settings => settings.SetRange(request.MinValue, request.MaxValue),
            cancellationToken);

    public Task<Result<Versioned<AttributeResponse>>> SetDecimalPlacesAsync(
        string code,
        string? ifMatch,
        SetDecimalPlacesRequest request,
        CancellationToken cancellationToken) =>
        ChangeSettingsAsync<NumberSettings>(
            code,
            ifMatch,
            "decimal places",
            settings => settings.SetDecimalPlaces(request.DecimalPlaces),
            cancellationToken);

    public Task<Result<Versioned<AttributeResponse>>> SetMaxCountAsync(
        string code,
        string? ifMatch,
        SetMaxCountRequest request,
        CancellationToken cancellationToken) =>
        ChangeSettingsAsync<AssetCollectionSettings>(
            code,
            ifMatch,
            "maximum count",
            settings => settings.SetMaxCount(request.MaxCount),
            cancellationToken);

    public Task<Result<Versioned<AttributeResponse>>> AddOptionAsync(
        string code,
        string? ifMatch,
        AddOptionRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var option = input.Parse(AttributeOptionCode.Create, request.Code, "code");
        var labels = input.ParseLabels(request.Labels, "labels");
        return ChangeSettingsAsync<SelectSettings>(
            code,
            ifMatch,
            "options",
            settings =>
            {
                var added = settings.AddOption(option!);
                return added.IsFailure
                    ? Result.Failure(added.Errors)
                    : Labels.SetAll(labels, (locale, text) => settings.SetOptionLabel(option!, locale, text));
            },
            cancellationToken,
            input);
    }

    public Task<Result<Versioned<AttributeResponse>>> RemoveOptionAsync(
        string code,
        string option,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var parsed = input.Parse(AttributeOptionCode.Create, option, "option");
        return ChangeAsync(
            code,
            ifMatch,
            input,
            async attribute =>
            {
                if (attribute.Settings is not SelectSettings settings)
                {
                    return Result.Failure(ApiErrors.SettingNotSupported(code, AttributeTypes.NameOf(attribute.Type), "options"));
                }

                if (settings.FindOption(parsed!) is { } found && await store.IsOptionUsedAsync(found.Id, cancellationToken))
                {
                    return Result.Failure(AttributeRules.OptionInUse(attribute.Code, found.Code));
                }

                return settings.RemoveOption(parsed!);
            },
            cancellationToken);
    }

    public Task<Result<Versioned<AttributeResponse>>> SetOptionLabelAsync(
        string code,
        string option,
        string locale,
        string? ifMatch,
        SetLabelRequest request,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var optionCode = input.Parse(AttributeOptionCode.Create, option, "option");
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeSettingsAsync<SelectSettings>(
            code,
            ifMatch,
            "options",
            settings => settings.SetOptionLabel(optionCode!, parsed!, request.Text),
            cancellationToken,
            input);
    }

    public Task<Result<Versioned<AttributeResponse>>> RemoveOptionLabelAsync(
        string code,
        string option,
        string locale,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var optionCode = input.Parse(AttributeOptionCode.Create, option, "option");
        var parsed = input.Parse(Locale.Create, locale, "locale");
        return ChangeSettingsAsync<SelectSettings>(
            code,
            ifMatch,
            "options",
            settings =>
            {
                var removed = settings.RemoveOptionLabel(optionCode!, parsed!);
                return removed.IsFailure
                    ? Result.Failure(removed.Errors)
                    : Labels.Remove(removed.Value, "option", option, parsed!);
            },
            cancellationToken,
            input);
    }

    public async Task<Result> DeleteAsync(string code, string? ifMatch, CancellationToken cancellationToken)
    {
        var input = new RequestReader();
        var attributeCode = input.Parse(AttributeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return input.ToResult();
        }

        return await Changes.DeleteAsync(
            await store.FindAttributeAsync(attributeCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            attribute => store.DeleteAsync(attribute, cancellationToken));
    }

    private static string? AssetFamilyOf(AttributeDefinition attribute, Func<AssetFamilyId, string?> codeOf) =>
        attribute.Settings is AssetCollectionSettings assets ? codeOf(assets.AssetFamilyId) : null;

    private static MeasurementFamily? MeasurementFamilyOf(
        RequestReader input,
        AttributeType? type,
        string? requested)
    {
        if (type != AttributeType.Measurement)
        {
            if (requested is not null)
            {
                input.Add(ApiErrors.OutOfRange("measurementFamily", "applies only to measurement attributes"));
            }

            return null;
        }

        if (requested is null)
        {
            input.Add(ApiErrors.Missing("measurementFamily"));
            return null;
        }

        var code = input.Parse(MeasurementFamilyCode.Create, requested, "measurementFamily");
        var family = code is null ? null : MeasurementFamilies.Find(code);
        if (code is not null && family is null)
        {
            input.Add(ApiErrors.UnknownReference("measurementFamily", "measurement family", requested));
        }

        return family;
    }

    private async Task<AssetFamily?> AssetFamilyOfAsync(
        RequestReader input,
        AttributeType? type,
        string? requested,
        CancellationToken cancellationToken)
    {
        if (type != AttributeType.AssetCollection)
        {
            if (requested is not null)
            {
                input.Add(ApiErrors.OutOfRange("assetFamily", "applies only to asset collection attributes"));
            }

            return null;
        }

        if (requested is null)
        {
            input.Add(ApiErrors.Missing("assetFamily"));
            return null;
        }

        var code = input.Parse(AssetFamilyCode.Create, requested, "assetFamily");
        var family = code is null ? null : await store.FindAssetFamilyAsync(code, cancellationToken);
        if (code is not null && family is null)
        {
            input.Add(ApiErrors.UnknownReference("assetFamily", "asset family", requested));
        }

        return family;
    }

    private Task<Result<Versioned<AttributeResponse>>> ChangeSettingsAsync<TSettings>(
        string code,
        string? ifMatch,
        string setting,
        Func<TSettings, Result> change,
        CancellationToken cancellationToken,
        RequestReader? input = null)
        where TSettings : AttributeSettings =>
        ChangeAsync(
            code,
            ifMatch,
            input ?? new RequestReader(),
            attribute => attribute.Settings is TSettings settings
                ? change(settings)
                : Result.Failure(ApiErrors.SettingNotSupported(code, AttributeTypes.NameOf(attribute.Type), setting)),
            cancellationToken);

    private Task<Result<Versioned<AttributeResponse>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<AttributeDefinition, Result> change,
        CancellationToken cancellationToken) =>
        ChangeAsync(code, ifMatch, input, attribute => Task.FromResult(change(attribute)), cancellationToken);

    /// <summary>
    /// Applies a change that reads stored products first, for example to check that an option is unused.
    /// </summary>
    private async Task<Result<Versioned<AttributeResponse>>> ChangeAsync(
        string code,
        string? ifMatch,
        RequestReader input,
        Func<AttributeDefinition, Task<Result>> change,
        CancellationToken cancellationToken)
    {
        var attributeCode = input.Parse(AttributeCode.Create, code, "code");
        if (input.HasErrors)
        {
            return Result.Failure<Versioned<AttributeResponse>>(input.Errors);
        }

        var changed = await Changes.ApplyAsync(
            await store.FindAttributeAsync(attributeCode!, cancellationToken),
            store.VersionOf,
            Kind,
            code,
            ifMatch,
            change,
            attribute => store.SaveAsync(attribute, cancellationToken));
        return await RespondAsync(changed, cancellationToken);
    }

    private async Task<Result<Versioned<AttributeResponse>>> RespondAsync(
        Result<Versioned<AttributeDefinition>> result,
        CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            return Result.Failure<Versioned<AttributeResponse>>(result.Errors);
        }

        var attribute = result.Value.Value;
        string? assetFamily = null;
        if (attribute.Settings is AssetCollectionSettings assets)
        {
            assetFamily = (await store.FindAssetFamilyAsync(assets.AssetFamilyId, cancellationToken))?.Code.Value;
        }

        return Result.Success(new Versioned<AttributeResponse>(
            AttributeResponse.From(attribute, assetFamily),
            result.Value.Version));
    }
}
