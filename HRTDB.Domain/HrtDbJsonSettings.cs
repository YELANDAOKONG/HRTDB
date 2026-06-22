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
/// string json = JsonConvert.SerializeObject(medicationLog, HrtDbJsonSettings.Default);
/// var log    = JsonConvert.DeserializeObject&lt;MedicationLog&gt;(json, HrtDbJsonSettings.Default);
/// </code>
/// Example — BSON:
/// <code>
/// byte[] bson = HrtDbJsonSettings.SerializeBson(medicationLog);
/// var log    = HrtDbJsonSettings.DeserializeBson&lt;MedicationLog&gt;(bson);
/// </code>
/// </remarks>
public static class HrtDbJsonSettings
{
    /// <summary>
    /// A shared <see cref="JsonSerializerSettings"/> instance with all required HRTDB converters
    /// pre-registered. Safe to reuse across threads (the settings object is not mutated after creation).
    /// </summary>
    public static readonly JsonSerializerSettings Default = BuildSettings();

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

    // ── BSON helpers ─────────────────────────────────────────────────────────

    /// <summary>Serializes <paramref name="value"/> to a BSON byte array.</summary>
    public static byte[] SerializeBson<T>(T value)
    {
        using var ms = new MemoryStream();
        using var writer = new BsonDataWriter(ms);
        JsonSerializer.CreateDefault(Default).Serialize(writer, value);
        return ms.ToArray();
    }

    /// <summary>Deserializes a BSON byte array into <typeparamref name="T"/>.</summary>
    public static T? DeserializeBson<T>(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var reader = new BsonDataReader(ms);
        return JsonSerializer.CreateDefault(Default).Deserialize<T>(reader);
    }
}
