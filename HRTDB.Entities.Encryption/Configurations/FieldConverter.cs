using System.Buffers.Binary;
using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class FieldConverter<T>(FieldCipher cipher) : ValueConverter<T, byte[]>(
    value => cipher.ComparisonToken(FieldEncoding.Encode(value!)),
    bytes => Decode(cipher.Decrypt(bytes, Size)))
{
    private static readonly int Size = FieldEncoding.SizeOf(typeof(T));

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
                var t when t == typeof(string) => FieldEncoding.Utf8.GetString(bytes),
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
