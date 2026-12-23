using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Domain.Converters;

/// <summary>
/// Newtonsoft.Json converter for <see cref="TimeOnly"/>.
/// Serializes as <c>"HH:mm:ss.fffffff"</c> (round-trip precision).
/// </summary>
public sealed class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm:ss.fffffff";

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, TimeOnly value, JsonSerializer serializer)
        => writer.WriteValue(value.ToString(Format, CultureInfo.InvariantCulture));

    /// <inheritdoc />
    public override TimeOnly ReadJson(
        JsonReader reader,
        Type objectType,
        TimeOnly existingValue,
        bool hasExistingValue,
        JsonSerializer serializer)
    {
        var raw = reader.Value?.ToString()
            ?? throw new JsonSerializationException("Expected a time string but got null.");

        return TimeOnly.ParseExact(raw, Format,
            CultureInfo.InvariantCulture);
    }
}
