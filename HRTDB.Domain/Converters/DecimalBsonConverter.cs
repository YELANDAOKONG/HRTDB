using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Domain.Converters;

internal sealed class DecimalBsonConverter : JsonConverter
{
    public override bool CanConvert(Type objectType)
        => objectType == typeof(decimal) || Nullable.GetUnderlyingType(objectType) == typeof(decimal);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        => writer.WriteValue(((decimal)value!).ToString("G29", CultureInfo.InvariantCulture));

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        if (reader.TokenType != JsonToken.String || reader.Value is not string value)
        {
            throw new JsonSerializationException("Expected a decimal string in BSON.");
        }

        var parsed = decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!string.Equals(value, parsed.ToString("G29", CultureInfo.InvariantCulture), StringComparison.Ordinal))
        {
            throw new JsonSerializationException("BSON decimal strings must use invariant G29 format.");
        }

        return parsed;
    }
}
