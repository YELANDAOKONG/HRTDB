using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Domain.Converters;

internal sealed class DateTimeOffsetBsonConverter : JsonConverter
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public override bool CanConvert(Type objectType)
        => objectType == typeof(DateTimeOffset)
            || Nullable.GetUnderlyingType(objectType) == typeof(DateTimeOffset);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        => writer.WriteValue(((DateTimeOffset)value!).UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.String || reader.Value is not string value)
        {
            throw new JsonSerializationException("Expected a UTC instant string in BSON.");
        }

        return DateTimeOffset.ParseExact(value, Format, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }
}
