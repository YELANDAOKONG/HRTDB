using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Data.Serialization;

internal sealed class ProtocolDateTimeOffsetJsonConverter : JsonConverter
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public override bool CanConvert(Type objectType) => objectType == typeof(DateTimeOffset)
        || Nullable.GetUnderlyingType(objectType) == typeof(DateTimeOffset);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteValue(((DateTimeOffset)value).ToUniversalTime().ToString(Format, CultureInfo.InvariantCulture));
    }

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null && Nullable.GetUnderlyingType(objectType) is not null)
        {
            return null;
        }

        if (reader.TokenType != JsonToken.String || reader.Value is not string value)
        {
            throw new JsonSerializationException("Expected a UTC instant string.");
        }

        return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }
}
