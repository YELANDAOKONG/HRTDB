using System.Buffers.Binary;
using System.Text;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class FieldEncoding
{
    internal static readonly UTF8Encoding Utf8 = new(false, true);

    internal static int SizeOf(Type type)
    {
        if (type == typeof(string) || type == typeof(byte[]))
        {
            return 0;
        }
        if (type == typeof(bool))
        {
            return 1;
        }
        if (type == typeof(int) || type.IsEnum || type == typeof(DateOnly))
        {
            return sizeof(int);
        }
        if (type == typeof(double))
        {
            return sizeof(double);
        }
        if (type == typeof(decimal))
        {
            return sizeof(decimal);
        }
        throw new NotSupportedException($"Unsupported encrypted field type: {type.Name}.");
    }

    internal static byte[] Encode(object value)
    {
        var bytes = new byte[SizeOf(value.GetType())];
        switch (value)
        {
            case byte[] content:
                return content.ToArray();
            case string text:
                return Utf8.GetBytes(text);
            case bool flag:
                bytes[0] = flag ? (byte)1 : (byte)0;
                break;
            case DateOnly date:
                BinaryPrimitives.WriteInt32LittleEndian(bytes, date.DayNumber);
                break;
            case int or Enum:
                BinaryPrimitives.WriteInt32LittleEndian(bytes, Convert.ToInt32(value));
                break;
            case double number:
                BinaryPrimitives.WriteDoubleLittleEndian(bytes, number);
                break;
            case decimal number:
                var parts = decimal.GetBits(number);
                for (var i = 0; i < parts.Length; i++)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * sizeof(int)), parts[i]);
                }
                break;
            default:
                throw new NotSupportedException("Unsupported encrypted value.");
        }
        return bytes;
    }
}
