using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Data.Serialization;

internal sealed class GeneralVersionProtocolConverter : JsonConverter
{
    public override bool CanConvert(Type objectType) => objectType == typeof(GeneralVersion);

    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        var version = (GeneralVersion)value!;
        writer.WriteStartObject();
        writer.WritePropertyName(nameof(GeneralVersion.Major));
        writer.WriteValue(version.Major);
        writer.WritePropertyName(nameof(GeneralVersion.Minor));
        writer.WriteValue(version.Minor);
        writer.WritePropertyName(nameof(GeneralVersion.Patch));
        writer.WriteValue(version.Patch);
        writer.WritePropertyName(nameof(GeneralVersion.Revision));
        writer.WriteValue(version.Revision);
        writer.WritePropertyName(nameof(GeneralVersion.Type));
        serializer.Serialize(writer, version.Type);
        writer.WritePropertyName(nameof(GeneralVersion.Tag));
        writer.WriteValue(version.Tag);
        writer.WritePropertyName(nameof(GeneralVersion.Hash));
        writer.WriteValue(version.Hash);
        writer.WritePropertyName(nameof(GeneralVersion.Build));
        writer.WriteValue(version.Build);
        writer.WritePropertyName(nameof(GeneralVersion.Comment));
        writer.WriteValue(version.Comment);
        writer.WriteEndObject();
    }

    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        var value = JObject.Load(reader, new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
        });
        return new GeneralVersion
        {
            Major = Required(value, nameof(GeneralVersion.Major)).Value<int>(),
            Minor = Required(value, nameof(GeneralVersion.Minor)).Value<int>(),
            Patch = Required(value, nameof(GeneralVersion.Patch)).Value<int>(),
            Revision = Required(value, nameof(GeneralVersion.Revision)).Value<int>(),
            Type = Required(value, nameof(GeneralVersion.Type)).ToObject<VersionType>(serializer),
            Tag = OptionalString(value, nameof(GeneralVersion.Tag)),
            Hash = OptionalString(value, nameof(GeneralVersion.Hash)),
            Build = OptionalString(value, nameof(GeneralVersion.Build)),
            Comment = OptionalString(value, nameof(GeneralVersion.Comment)),
        };
    }

    private static JToken Required(JObject value, string name) => value[name]
        ?? throw new InvalidDataException($"The GeneralVersion member {name} is required.");

    private static string? OptionalString(JObject value, string name)
    {
        var token = value[name];
        if (token is null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token.Type != JTokenType.String)
        {
            throw new InvalidDataException($"The GeneralVersion member {name} must be a string or null.");
        }

        return token.Value<string>();
    }
}
