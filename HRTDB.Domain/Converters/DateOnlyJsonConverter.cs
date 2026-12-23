using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Domain.Converters;

/// <summary>
/// Newtonsoft.Json converter for <see cref="DateOnly"/> and <see cref="DateOnly?"/>.
/// Serializes as ISO 8601 date string: <c>"yyyy-MM-dd"</c>.
/// </summary>
public sealed class DateOnlyJsonConverter : JsonConverter<DateOnly>
{
    private const string Format = "yyyy-MM-dd";

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, DateOnly value, JsonSerializer serializer)
        => writer.WriteValue(value.ToString(Format, CultureInfo.InvariantCulture));

    /// <inheritdoc />
    public override DateOnly ReadJson(
        JsonReader reader,
        Type objectType,
        DateOnly existingValue,
        bool hasExistingValue,
        JsonSerializer serializer)
    {
        var raw = reader.Value?.ToString()
            ?? throw new JsonSerializationException("Expected a date string but got null.");

        return DateOnly.ParseExact(raw, Format,
            CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// Newtonsoft.Json converter for <see cref="DateOnly?"/>.
/// Serializes as <c>"yyyy-MM-dd"</c> or JSON <c>null</c>.
/// </summary>
public sealed class NullableDateOnlyJsonConverter : JsonConverter<DateOnly?>
{
    private const string Format = "yyyy-MM-dd";

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, DateOnly? value, JsonSerializer serializer)
    {
        if (value is null)
            writer.WriteNull();
        else
            writer.WriteValue(value.Value.ToString(Format, CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public override DateOnly? ReadJson(
        JsonReader reader,
        Type objectType,
        DateOnly? existingValue,
        bool hasExistingValue,
        JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        var raw = reader.Value?.ToString()
            ?? throw new JsonSerializationException("Expected a date string but got null.");

        return DateOnly.ParseExact(raw, Format,
            CultureInfo.InvariantCulture);
    }
}
