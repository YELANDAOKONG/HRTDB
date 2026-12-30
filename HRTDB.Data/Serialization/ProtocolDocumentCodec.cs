using System.Globalization;
using System.Text;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

using HRTDB.Data.Enums;
using HRTDB.Domain;

using YamlDotNet.RepresentationModel;

namespace HRTDB.Data.Serialization;

internal static class ProtocolDocumentCodec
{
    private static readonly JsonSerializerSettings JsonSettings = CreateJsonSettings();
    private static readonly JsonSerializerSettings MessagePackSettings = CreateJsonSettings(new ProtocolDecimalStringConverter());

    public static JToken Read(ReadOnlyMemory<byte> data, DataFormat format)
    {
        return format switch
        {
            DataFormat.Json => ReadJson(data.Span),
            DataFormat.Yaml => ReadYaml(data.Span),
            DataFormat.Bson => ReadBson(data.Span),
            DataFormat.MessagePack => MessagePackDocumentCodec.Read(data),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    public static byte[] Write(object value, DataFormat format)
    {
        ArgumentNullException.ThrowIfNull(value);

        return format switch
        {
            DataFormat.Json => Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value, JsonSettings)),
            DataFormat.Yaml => Encoding.UTF8.GetBytes(WriteYaml(JToken.FromObject(value, JsonSerializer.Create(JsonSettings)))),
            DataFormat.Bson => HrtDbSerializationSettings.SerializeBson(value, new GeneralVersionProtocolConverter()),
            DataFormat.MessagePack => MessagePackDocumentCodec.Write(JObject.FromObject(value, JsonSerializer.Create(MessagePackSettings))),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    public static T Deserialize<T>(JToken token, DataFormat format)
    {
        var serializer = JsonSerializer.Create(format == DataFormat.MessagePack ? MessagePackSettings : JsonSettings);
        return token.ToObject<T>(serializer)
            ?? throw new InvalidDataException("The document root cannot be null.");
    }

    private static JToken ReadJson(ReadOnlySpan<byte> data)
    {
        using var stream = new MemoryStream(data.ToArray(), writable: false);
        using var reader = new JsonTextReader(new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false))
        {
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Decimal,
        };
        return JToken.Load(reader, new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
            CommentHandling = CommentHandling.Ignore,
            LineInfoHandling = LineInfoHandling.Load,
        });
    }

    private static JToken ReadBson(ReadOnlySpan<byte> data)
    {
        ValidateBsonMembers(data);
        using var stream = new MemoryStream(data.ToArray(), writable: false);
        using var reader = new Newtonsoft.Json.Bson.BsonDataReader(stream)
        {
            DateParseHandling = DateParseHandling.None,
        };
        var token = JToken.ReadFrom(reader);
        if (stream.Position != stream.Length)
        {
            throw new InvalidDataException("BSON input must contain exactly one document.");
        }

        return token;
    }

    private static void ValidateBsonMembers(ReadOnlySpan<byte> data)
    {
        using var stream = new MemoryStream(data.ToArray(), writable: false);
        using var reader = new Newtonsoft.Json.Bson.BsonDataReader(stream)
        {
            DateParseHandling = DateParseHandling.None,
        };
        var members = new Stack<HashSet<string>>();
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonToken.StartObject:
                    members.Push(new HashSet<string>(StringComparer.Ordinal));
                    break;
                case JsonToken.PropertyName:
                    if (members.Count == 0 || reader.Value is not string name || !members.Peek().Add(name))
                    {
                        throw new InvalidDataException("BSON mappings must not contain duplicate or misplaced members.");
                    }

                    break;
                case JsonToken.EndObject:
                    if (members.Count == 0)
                    {
                        throw new InvalidDataException("BSON input contains an invalid object boundary.");
                    }

                    members.Pop();
                    break;
                default:
                    break;
            }
        }

        if (members.Count != 0 || stream.Position != stream.Length)
        {
            throw new InvalidDataException("BSON input must contain exactly one document.");
        }
    }

    private static JToken ReadYaml(ReadOnlySpan<byte> data)
    {
        var text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(data);
        var stream = new YamlStream();
        using var reader = new StringReader(text);
        stream.Load(reader);
        if (stream.Documents.Count != 1)
        {
            throw new InvalidDataException("YAML input must contain exactly one document.");
        }

        return ConvertYamlNode(stream.Documents[0].RootNode);
    }

    private static JToken ConvertYamlNode(YamlNode node)
    {
        if (!node.Anchor.IsEmpty || !node.Tag.IsEmpty)
        {
            throw new InvalidDataException("YAML anchors and explicit tags are not supported.");
        }

        if (node is YamlMappingNode mapping)
        {
            var result = new JObject();
            foreach (var pair in mapping.Children)
            {
                if (pair.Key is not YamlScalarNode key || key.Value is null)
                {
                    throw new InvalidDataException("YAML mapping keys must be strings.");
                }

                if (result.Property(key.Value, StringComparison.Ordinal) is not null)
                {
                    throw new InvalidDataException("YAML mappings must not contain duplicate keys.");
                }

                result.Add(key.Value, ConvertYamlNode(pair.Value));
            }

            return result;
        }

        if (node is YamlSequenceNode sequence)
        {
            var result = new JArray();
            foreach (var item in sequence.Children)
            {
                result.Add(ConvertYamlNode(item));
            }

            return result;
        }

        if (node is YamlScalarNode scalar)
        {
            return ConvertYamlScalar(scalar);
        }

        throw new InvalidDataException("YAML input contains an unsupported node.");
    }

    private static JToken ConvertYamlScalar(YamlScalarNode scalar)
    {
        if (scalar.Style is not YamlDotNet.Core.ScalarStyle.Plain and
            not YamlDotNet.Core.ScalarStyle.SingleQuoted and
            not YamlDotNet.Core.ScalarStyle.DoubleQuoted)
        {
            throw new InvalidDataException("YAML scalar styles must be plain or quoted.");
        }

        var value = scalar.Value ?? string.Empty;
        if (scalar.Style is YamlDotNet.Core.ScalarStyle.SingleQuoted or YamlDotNet.Core.ScalarStyle.DoubleQuoted)
        {
            return value;
        }

        if (value == "null")
        {
            return JValue.CreateNull();
        }

        if (value == "true")
        {
            return true;
        }

        if (value == "false")
        {
            return false;
        }

        if (!IsJsonNumber(value))
        {
            throw new InvalidDataException("Plain YAML scalars must be JSON-compatible values.");
        }

        if (!value.Contains('.') && !value.Contains('e', StringComparison.OrdinalIgnoreCase) &&
            long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
        {
            return new JValue(integer);
        }

        if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            throw new InvalidDataException("Plain YAML numbers must be finite decimal values.");
        }

        return new JValue(number);
    }

    private static string WriteYaml(JToken token)
    {
        var builder = new StringBuilder();
        WriteYamlNode(token, builder, 0, null);
        return builder.ToString();
    }

    private static void WriteYamlNode(JToken token, StringBuilder builder, int indentation, string? propertyName)
    {
        var prefix = new string(' ', indentation);
        if (propertyName is not null)
        {
            builder.Append(prefix).Append(propertyName).Append(':');
            if (token is not JObject and not JArray)
            {
                builder.Append(' ').Append(FormatYamlScalar(token));
            }
            else if (!token.HasValues)
            {
                builder.Append(token is JObject ? " {}" : " []");
            }

            builder.Append('\n');
        }

        switch (token)
        {
            case JObject obj when obj.HasValues:
                foreach (var property in obj.Properties())
                {
                    WriteYamlNode(property.Value, builder, propertyName is null ? indentation : indentation + 2, property.Name);
                }

                break;
            case JArray array when array.HasValues:
                foreach (var item in array)
                {
                    WriteYamlArrayItem(item, builder, propertyName is null ? indentation : indentation + 2);
                }

                break;
            case JObject when propertyName is null:
                builder.Append("{}\n");
                break;
            case JArray when propertyName is null:
                builder.Append("[]\n");
                break;
        }
    }

    private static void WriteYamlArrayItem(JToken token, StringBuilder builder, int indentation)
    {
        var prefix = new string(' ', indentation);
        if (token is JObject obj && obj.HasValues)
        {
            builder.Append(prefix).Append("-\n");
            foreach (var property in obj.Properties())
            {
                WriteYamlNode(property.Value, builder, indentation + 2, property.Name);
            }
        }
        else if (token is JArray array && array.HasValues)
        {
            builder.Append(prefix).Append("-\n");
            foreach (var item in array)
            {
                WriteYamlArrayItem(item, builder, indentation + 2);
            }
        }
        else
        {
            builder.Append(prefix).Append("- ").Append(FormatYamlScalar(token)).Append('\n');
        }
    }

    private static string FormatYamlScalar(JToken token)
    {
        return token.Type switch
        {
            JTokenType.Null => "null",
            JTokenType.Boolean => token.Value<bool>() ? "true" : "false",
            JTokenType.Integer or JTokenType.Float => Convert.ToString(((JValue)token).Value, CultureInfo.InvariantCulture)!,
            JTokenType.String => JsonConvert.ToString(token.Value<string>()),
            JTokenType.Bytes => JsonConvert.ToString(Convert.ToBase64String(token.Value<byte[]>()!)),
            JTokenType.Date => JsonConvert.ToString(FormatDateToken((JValue)token)),
            JTokenType.TimeSpan => JsonConvert.ToString(token.Value<TimeSpan>().ToString("c", CultureInfo.InvariantCulture)),
            JTokenType.Guid => JsonConvert.ToString(token.Value<Guid>().ToString("D")),
            _ => throw new InvalidDataException($"The document contains an unsupported scalar type {token.Type}.")
        };
    }

    private static string FormatDateToken(JValue token)
    {
        return token.Value switch
        {
            DateTimeOffset value => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
            DateTime value => new DateTimeOffset(value.ToUniversalTime(), TimeSpan.Zero)
                .ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
            _ => throw new InvalidDataException("The document contains an unsupported date value.")
        };
    }

    private static bool IsJsonNumber(string value)
    {
        const string pattern = "^-?(0|[1-9][0-9]*)(\\.[0-9]+)?([eE][+-]?[0-9]+)?$";
        return System.Text.RegularExpressions.Regex.IsMatch(value, pattern, System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }

    private static JsonSerializerSettings CreateJsonSettings(JsonConverter? decimalConverter = null)
    {
        var settings = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver(),
            NullValueHandling = NullValueHandling.Ignore,
            DateParseHandling = DateParseHandling.None,
            Formatting = Formatting.None,
            Culture = CultureInfo.InvariantCulture,
        };
        foreach (var converter in HrtDbSerializationSettings.Default.Converters)
        {
            settings.Converters.Add(converter);
        }

        settings.Converters.Insert(0, new GeneralVersionProtocolConverter());
        settings.Converters.Insert(0, new ProtocolDateTimeOffsetJsonConverter());
        if (decimalConverter is not null)
        {
            settings.Converters.Insert(0, decimalConverter);
        }

        return settings;
    }
}
