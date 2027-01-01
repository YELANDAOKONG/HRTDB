using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class FieldConverter<T>(FieldCipher cipher) : ValueConverter<T, byte[]>(
    value => cipher.Encrypt(Encode(value), Size == 0),
    bytes => Decode(cipher.Decrypt(bytes, Size)))
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly int Size = GetSize();

    private static int GetSize()
    {
        var type = typeof(T);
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

    internal static byte[] Encode(T value)
    {
        var bytes = new byte[Size];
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

    private static T Decode(byte[] bytes)
    {
        if (typeof(T) == typeof(byte[]))
        {
            return (T)(object)bytes;
        }
        try
        {
            object result = typeof(T) switch
            {
                var t when t == typeof(string) => Utf8.GetString(bytes),
                var t when t == typeof(bool) => bytes[0] != 0,
                var t when t == typeof(int) => BinaryPrimitives.ReadInt32LittleEndian(bytes),
                var t when t.IsEnum => Enum.ToObject(t, BinaryPrimitives.ReadInt32LittleEndian(bytes)),
                var t when t == typeof(DateOnly) => DateOnly.FromDayNumber(BinaryPrimitives.ReadInt32LittleEndian(bytes)),
                var t when t == typeof(double) => BinaryPrimitives.ReadDoubleLittleEndian(bytes),
                var t when t == typeof(decimal) => new decimal([
                    BinaryPrimitives.ReadInt32LittleEndian(bytes),
                    BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4)),
                    BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8)),
                    BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))]),
                _ => throw new NotSupportedException("Unsupported encrypted value.")
            };
            return (T)result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
