using System.Globalization;

using Newtonsoft.Json;

namespace HRTDB.Data.Serialization;

internal sealed class ProtocolDecimalStringConverter : JsonConverter
{
    public override bool CanConvert(Type objectType) => objectType == typeof(decimal)
        || Nullable.GetUnderlyingType(objectType) == typeof(decimal);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value is decimal number)
        {
            writer.WriteValue(number.ToString("G29", CultureInfo.InvariantCulture));
        }
        else
        {
            writer.WriteNull();
        }
    }

    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        return reader.TokenType switch
        {
            JsonToken.String when reader.Value is string value =>
                decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture),
            JsonToken.Null => null,
            _ => throw new InvalidDataException("Expected a protocol decimal string."),
        };
    }
}
