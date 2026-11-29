using System.Text.Json;
using System.Text.Json.Serialization;
using Sortiment.Core;

namespace Sortiment.Storage.PostgreSql.Persistence;

/// <summary>
/// Reads and writes the <c>jsonb</c> columns of the persistence model.
/// </summary>
internal static class JsonColumns
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Writes labels as an object from BCP 47 tag to text, with the locales in ordinal order so that equal labels
    /// are stored identically.
    /// </summary>
    public static string WriteLabels(IReadOnlyDictionary<Locale, string> labels) =>
        JsonSerializer.Serialize(
            labels.OrderBy(label => label.Key.Code, StringComparer.Ordinal)
                .ToDictionary(label => label.Key.Code, label => label.Value),
            Options);

    public static Dictionary<Locale, string> ReadLabels(string json) =>
        (JsonSerializer.Deserialize<Dictionary<string, string>>(json, Options) ?? [])
            .ToDictionary(label => Locale.Parse(label.Key), label => label.Value);

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Read<T>(string json)
        where T : new() =>
        JsonSerializer.Deserialize<T>(json, Options) ?? new T();
}
