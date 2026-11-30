using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// Reads the codes, locales and labels of a request, collecting every error instead of stopping at the first. Each
/// error names the request field it is about.
/// </summary>
internal sealed class RequestReader
{
    private readonly List<ResultError> _errors = [];

    public bool HasErrors => _errors.Count > 0;

    public IReadOnlyList<ResultError> Errors => _errors;

    /// <summary>
    /// Parses a value, such as a code or a locale, with its domain factory.
    /// </summary>
    /// <returns>The parsed value, or <see langword="null"/> if it is not valid.</returns>
    public T? Parse<T>(Func<string?, Result<T>> create, string? value, string field)
        where T : class
    {
        var result = create(value);
        if (result.IsSuccess)
        {
            return result.Value;
        }

        _errors.AddRange(result.Errors.Select(error => error.WithContext(ApiErrors.FieldKey, field)));
        return null;
    }

    /// <summary>
    /// Parses a list of values, such as locales. A missing list is reported as missing.
    /// </summary>
    public List<T> ParseAll<T>(Func<string?, Result<T>> create, IReadOnlyList<string?>? values, string field)
        where T : class
    {
        if (values is null)
        {
            Add(ApiErrors.Missing(field));
            return [];
        }

        var parsed = new List<T>();
        for (var index = 0; index < values.Count; index++)
        {
            if (Parse(create, values[index], $"{field}[{index}]") is { } value)
            {
                parsed.Add(value);
            }
        }

        return parsed;
    }

    /// <summary>
    /// Parses labels by locale tag. Their texts are checked by the domain when they are set.
    /// </summary>
    public List<KeyValuePair<Locale, string?>> ParseLabels(IReadOnlyDictionary<string, string?>? labels, string field)
    {
        var parsed = new List<KeyValuePair<Locale, string?>>();
        foreach (var (tag, text) in labels ?? new Dictionary<string, string?>())
        {
            if (Parse(Locale.Create, tag, $"{field}.{tag}") is { } locale)
            {
                parsed.Add(new(locale, text));
            }
        }

        return parsed;
    }

    public void Add(ResultError error) => _errors.Add(error);

    /// <summary>
    /// Gets the collected errors as a result.
    /// </summary>
    public Result ToResult() => HasErrors ? Result.Failure(_errors) : Result.Success();
}
