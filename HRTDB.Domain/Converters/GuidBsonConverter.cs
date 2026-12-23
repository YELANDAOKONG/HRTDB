using Newtonsoft.Json;

namespace HRTDB.Domain.Converters;

internal sealed class GuidBsonConverter : JsonConverter
{
    public override bool CanConvert(Type objectType)
        => objectType == typeof(Guid) || Nullable.GetUnderlyingType(objectType) == typeof(Guid);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        => writer.WriteValue(((Guid)value!).ToString("D").ToLowerInvariant());

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.String || reader.Value is not string value)
        {
            throw new JsonSerializationException("Expected a UUID string in BSON.");
        }

        return Guid.ParseExact(value, "D");
    }
}
