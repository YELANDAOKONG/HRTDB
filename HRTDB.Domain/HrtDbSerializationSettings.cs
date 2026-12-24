using Newtonsoft.Json;
using Newtonsoft.Json.Bson;
using Newtonsoft.Json.Serialization;

using HRTDB.Domain.Converters;

namespace HRTDB.Domain;

/// <summary>
/// Provides pre-configured Newtonsoft.Json serialization settings for all HRTDB domain models.
/// </summary>
/// <remarks>
/// Use <see cref="Default"/> for JSON and <see cref="SerializeBson"/> / <see cref="DeserializeBson{T}"/>
/// for BSON. These settings handle <see cref="DateOnly"/> and <see cref="TimeOnly"/> correctly.
/// <para/>
/// Example — JSON:
/// <code>
/// string json = JsonConvert.SerializeObject(medicationLog, HrtDbSerializationSettings.Default);
/// var log    = JsonConvert.DeserializeObject&lt;MedicationLog&gt;(json, HrtDbSerializationSettings.Default);
/// </code>
/// Example — BSON:
/// <code>
/// byte[] bson = HrtDbSerializationSettings.SerializeBson(medicationLog);
/// var log    = HrtDbSerializationSettings.DeserializeBson&lt;MedicationLog&gt;(bson);
/// </code>
/// </remarks>
public static class HrtDbSerializationSettings
{
    /// <summary>
    /// A shared <see cref="JsonSerializerSettings"/> instance with all required HRTDB converters
    /// pre-registered. Do not mutate it after initialization; serializer use is safe across threads.
    /// </summary>
    public static readonly JsonSerializerSettings Default = BuildSettings();

    private static readonly JsonSerializerSettings BsonSettings = BuildBsonSettings();

    private static JsonSerializerSettings BuildSettings() => new()
    {
        // Property names match C# identifiers exactly (PascalCase).
        ContractResolver = new DefaultContractResolver(),

        // Serialise enums as their string names for readability and forward-compatibility.
        Converters =
        {
            new Newtonsoft.Json.Converters.StringEnumConverter(),
            new DateOnlyJsonConverter(),
            new NullableDateOnlyJsonConverter(),
            new TimeOnlyJsonConverter(),
            new NullableTimeOnlyJsonConverter(),
        },

        // Omit null properties to keep payloads compact.
        NullValueHandling = NullValueHandling.Ignore,

        // ISO 8601 date handling is taken over by the custom converters above.
        DateParseHandling = DateParseHandling.None,

        Formatting = Formatting.None,
    };

    private static JsonSerializerSettings BuildBsonSettings()
    {
        // BSON's legacy writer cannot preserve decimal values or 100 ns instants as native scalar types.
        var settings = BuildSettings();
        settings.Converters.Insert(0, new DecimalBsonConverter());
        settings.Converters.Insert(0, new GuidBsonConverter());
        settings.Converters.Insert(0, new DateTimeOffsetBsonConverter());
        return settings;
    }

    // ── BSON helpers ─────────────────────────────────────────────────────────

    /// <summary>Serializes <paramref name="value"/> to a BSON byte array.</summary>
    public static byte[] SerializeBson<T>(T value)
    {
        return SerializeBson(value, BsonSettings);
    }

    /// <summary>Serializes a BSON document with additional converters for an adapter-specific wire shape.</summary>
    public static byte[] SerializeBson<T>(T value, params JsonConverter[] additionalConverters)
    {
        ArgumentNullException.ThrowIfNull(additionalConverters);
        var settings = BuildBsonSettings(additionalConverters);
        return SerializeBson(value, settings);
    }

    private static byte[] SerializeBson<T>(T value, JsonSerializerSettings settings)
    {
        using var ms = new MemoryStream();
        using var writer = new BsonDataWriter(ms);
        JsonSerializer.CreateDefault(settings).Serialize(writer, value);
        return ms.ToArray();
    }

    /// <summary>Deserializes a BSON byte array into <typeparamref name="T"/>.</summary>
    public static T? DeserializeBson<T>(byte[] data)
    {
        return DeserializeBson<T>(data, BsonSettings);
    }

    /// <summary>Deserializes a BSON document with additional converters for an adapter-specific wire shape.</summary>
    public static T? DeserializeBson<T>(byte[] data, params JsonConverter[] additionalConverters)
    {
        ArgumentNullException.ThrowIfNull(additionalConverters);
        return DeserializeBson<T>(data, BuildBsonSettings(additionalConverters));
    }

    private static T? DeserializeBson<T>(byte[] data, JsonSerializerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(data);
        using var ms = new MemoryStream(data);
        using var reader = new BsonDataReader(ms);
        var result = JsonSerializer.CreateDefault(settings).Deserialize<T>(reader);
        if (ms.Position != ms.Length)
        {
            throw new JsonSerializationException("BSON input must contain exactly one document.");
        }

        return result;
    }

    private static JsonSerializerSettings BuildBsonSettings(IEnumerable<JsonConverter> additionalConverters)
    {
        var settings = BuildBsonSettings();
        foreach (var converter in additionalConverters.Reverse())
        {
            settings.Converters.Insert(0, converter);
        }

        return settings;
    }
}
