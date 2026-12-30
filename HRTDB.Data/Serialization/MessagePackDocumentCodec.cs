using System.Globalization;
using System.Text;

using MessagePack;
using Newtonsoft.Json.Linq;

namespace HRTDB.Data.Serialization;

internal static class MessagePackDocumentCodec
{
    private const int MaxDocumentBytes = 128 * 1024 * 1024;
    private const int MaxDepth = 32;
    private const int MaxNodes = 1_000_000;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static JObject Read(ReadOnlyMemory<byte> data)
    {
        CheckDocumentSize(data.Length);
        var reader = new MessagePackReader(data);
        var remainingNodes = MaxNodes;
        try
        {
            if (reader.End || reader.NextMessagePackType != MessagePackType.Map)
            {
                throw new InvalidDataException("The MessagePack document root must be a map.");
            }

            var root = (JObject)ReadNode(ref reader, 1, ref remainingNodes);
            if (!reader.End)
            {
                throw new InvalidDataException("MessagePack input must contain exactly one document.");
            }

            return root;
        }
        catch (Exception error) when (error is MessagePackSerializationException or EndOfStreamException
            or OverflowException or DecoderFallbackException)
        {
            throw new InvalidDataException("The MessagePack document contains invalid data.");
        }
        finally
        {
            reader.Dispose();
        }
    }

    public static byte[] Write(JObject root)
    {
        MessagePackWriter writer = new();
        var remainingNodes = MaxNodes;
        try
        {
            WriteNode(ref writer, root, 1, ref remainingNodes);
            CheckDocumentSize(writer.BytesWritten);
            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private static JToken ReadNode(ref MessagePackReader reader, int depth, ref int remainingNodes)
    {
        CheckNodeBudget(depth, ref remainingNodes);
        switch (reader.NextMessagePackType)
        {
            case MessagePackType.Map:
                var memberCount = reader.ReadMapHeader();
                CheckChildCount(memberCount, remainingNodes);
                var map = new JObject();
                for (var index = 0; index < memberCount; index++)
                {
                    var name = ReadString(ref reader);
                    if (map.Property(name, StringComparison.Ordinal) is not null)
                    {
                        throw new InvalidDataException("MessagePack maps must not contain duplicate keys.");
                    }

                    map.Add(name, ReadNode(ref reader, depth + 1, ref remainingNodes));
                }

                return map;
            case MessagePackType.Array:
                var elementCount = reader.ReadArrayHeader();
                CheckChildCount(elementCount, remainingNodes);
                var array = new JArray();
                for (var index = 0; index < elementCount; index++)
                {
                    array.Add(ReadNode(ref reader, depth + 1, ref remainingNodes));
                }

                return array;
            case MessagePackType.String:
                return new JValue(ReadString(ref reader));
            case MessagePackType.Binary:
                return new JValue(reader.ReadBinary());
            case MessagePackType.Integer:
                return new JValue(reader.ReadInt64());
            case MessagePackType.Float when reader.TryPeek(out var code) && code == MessagePackCode.Float64:
                var number = reader.ReadDouble();
                if (!double.IsFinite(number))
                {
                    throw new InvalidDataException("MessagePack floating point values must be finite.");
                }

                return new JValue(number);
            case MessagePackType.Boolean:
                return new JValue(reader.ReadBoolean());
            case MessagePackType.Nil:
                reader.TryReadNil();
                return JValue.CreateNull();
            default:
                throw new InvalidDataException("The MessagePack document contains an unsupported value type.");
        }
    }

    private static string ReadString(ref MessagePackReader reader)
    {
        if (reader.NextMessagePackType != MessagePackType.String)
        {
            throw new InvalidDataException("MessagePack map keys must be strings.");
        }

        var length = reader.ReadStringHeader();
        return StrictUtf8.GetString(reader.ReadRaw(length));
    }

    private static void WriteNode(ref MessagePackWriter writer, JToken token, int depth, ref int remainingNodes)
    {
        CheckNodeBudget(depth, ref remainingNodes);
        switch (token.Type)
        {
            case JTokenType.Object:
                var map = (JObject)token;
                CheckChildCount(map.Count, remainingNodes);
                writer.WriteMapHeader(map.Count);
                foreach (var member in map.Properties())
                {
                    WriteString(ref writer, member.Name);
                    WriteNode(ref writer, member.Value, depth + 1, ref remainingNodes);
                }

                break;
            case JTokenType.Array:
                var array = (JArray)token;
                CheckChildCount(array.Count, remainingNodes);
                writer.WriteArrayHeader(array.Count);
                foreach (var element in array)
                {
                    WriteNode(ref writer, element, depth + 1, ref remainingNodes);
                }

                break;
            case JTokenType.String:
                WriteString(ref writer, token.Value<string>()!);
                break;
            case JTokenType.Bytes:
                var bytes = token.Value<byte[]>()!;
                CheckDocumentSize(writer.BytesWritten + (long)bytes.Length);
                writer.WriteBinary(bytes.AsSpan());
                break;
            case JTokenType.Integer:
                writer.WriteInt64(token.Value<long>());
                break;
            case JTokenType.Float when double.IsFinite(token.Value<double>()):
                writer.WriteDouble(token.Value<double>());
                break;
            case JTokenType.Boolean:
                writer.WriteBoolean(token.Value<bool>());
                break;
            case JTokenType.Null:
                writer.WriteNil();
                break;
            case JTokenType.Guid:
                WriteString(ref writer, token.Value<Guid>().ToString("D"));
                break;
            case JTokenType.TimeSpan:
                WriteString(ref writer, token.Value<TimeSpan>().ToString("c", CultureInfo.InvariantCulture));
                break;
            default:
                throw new InvalidDataException("The MessagePack document contains an unsupported value.");
        }
    }

    private static void WriteString(ref MessagePackWriter writer, string value)
    {
        int length;
        try
        {
            length = StrictUtf8.GetByteCount(value);
        }
        catch (EncoderFallbackException)
        {
            throw new InvalidDataException("The MessagePack document contains an invalid string.");
        }

        CheckDocumentSize(writer.BytesWritten + (long)length);
        writer.WriteString(value);
    }

    private static void CheckDocumentSize(long length)
    {
        if (length > MaxDocumentBytes)
        {
            throw new InvalidDataException("The MessagePack document exceeds the supported size.");
        }
    }

    private static void CheckNodeBudget(int depth, ref int remainingNodes)
    {
        if (depth > MaxDepth)
        {
            throw new InvalidDataException("The MessagePack document exceeds the supported nesting depth.");
        }

        CheckChildCount(1, remainingNodes);
        remainingNodes--;
    }

    private static void CheckChildCount(int count, int remainingNodes)
    {
        if (count > remainingNodes)
        {
            throw new InvalidDataException("The MessagePack document exceeds the supported value count.");
        }
    }
}
