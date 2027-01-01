using System.Buffers.Binary;

using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class EnumList<T> where T : struct, Enum
{
    internal static readonly ValueConverter<List<T>, byte[]> Converter = new(
        values => Encode(values), bytes => Decode(bytes));

    internal static readonly ValueComparer<List<T>> Comparer = new(
        (left, right) => left!.SequenceEqual(right!),
        values => values.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        values => values.ToList());

    private static byte[] Encode(List<T> values)
    {
        var result = new byte[checked(values.Count * sizeof(int))];
        for (var i = 0; i < values.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(i * sizeof(int)), Convert.ToInt32(values[i]));
        }
        return result;
    }

    private static List<T> Decode(byte[] bytes)
    {
        var values = new List<T>();
        for (var i = 0; i < bytes.Length; i += sizeof(int))
        {
            values.Add((T)Enum.ToObject(typeof(T), BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i))));
        }
        return values;
    }
}
