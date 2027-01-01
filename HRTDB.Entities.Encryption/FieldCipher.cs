using System.Buffers.Binary;
using System.Security.Cryptography;

using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Entities.Encryption;

internal sealed class FieldCipher(StoreKeys keys, string field)
{
    private const int BlockSize = 16;
    private const int UnitSize = 1 << 20;
    private const int TagSize = MessageAuthentication.TagLength;

    // EF compares provider values when multiple entities share a table. This token is never persisted.
    internal byte[] ComparisonToken(byte[] value)
    {
        try
        {
            return keys.Tag("Comparison " + field, value);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(value);
        }
    }

    // One tag covers all ordered tweak/ciphertext pairs, including the final partial unit.
    internal byte[] Encrypt(byte[] value, bool variable, string row)
    {
        var length = checked(value.Length + (variable ? sizeof(int) : 0));
        var padded = new byte[Math.Max(BlockSize, length)];
        try
        {
            if (variable)
            {
                BinaryPrimitives.WriteInt32LittleEndian(padded, value.Length);
            }
            value.CopyTo(padded, length - value.Length);
            RandomNumberGenerator.Fill(padded.AsSpan(length));
            var units = UnitCount(padded.Length);
            var result = new byte[checked(padded.Length + units * BlockSize + TagSize)];
            var source = padded.AsSpan();
            var output = result.AsSpan();
            for (var i = 0; i < units; i++)
            {
                var size = NextSize(source.Length);
                var tweak = output[..BlockSize];
                RandomNumberGenerator.Fill(tweak);
                StorageEncryption.Encrypt(keys.Storage, tweak, source[..size]).CopyTo(output[BlockSize..]);
                source = source[size..];
                output = output[(BlockSize + size)..];
            }
            keys.Tag("Field " + field + " " + row, result.AsSpan(..^TagSize)).CopyTo(output);
            return result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
            CryptographicOperations.ZeroMemory(value);
        }
    }

    internal byte[] Decrypt(byte[] projection, int fixedSize)
    {
        var separator = Array.IndexOf(projection, (byte)0);
        if (separator <= 0 || separator > 128)
        {
            throw new CryptographicException("Invalid field identity.");
        }
        var row = System.Text.Encoding.UTF8.GetString(projection, 0, separator);
        var data = projection.AsSpan(separator + 1);
        if (data.Length < TagSize + 2 * BlockSize ||
            !CryptographicOperations.FixedTimeEquals(keys.Tag("Field " + field + " " + row, data[..^TagSize]),
                data[^TagSize..]))
        {
            throw new CryptographicException("Field authentication failed.");
        }

        var input = data[..^TagSize];
        var units = (input.Length - 1) / (UnitSize + BlockSize) + 1;
        var padded = new byte[input.Length - units * BlockSize];
        try
        {
            var destination = padded.AsSpan();
            while (!destination.IsEmpty)
            {
                var size = NextSize(destination.Length);
                var unit = StorageEncryption.Decrypt(keys.Storage, input[..BlockSize], input.Slice(BlockSize, size));
                unit.CopyTo(destination);
                CryptographicOperations.ZeroMemory(unit);
                input = input[(BlockSize + size)..];
                destination = destination[size..];
            }
            var offset = fixedSize == 0 ? sizeof(int) : 0;
            var length = fixedSize == 0 ? BinaryPrimitives.ReadInt32LittleEndian(padded) : fixedSize;
            if (length < 0 || length > padded.Length - offset || Math.Max(BlockSize, offset + length) != padded.Length)
            {
                throw new CryptographicException("Invalid field length.");
            }
            return padded.AsSpan(offset, length).ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
        }
    }

    private static int UnitCount(int length) => (length - 1) / UnitSize + 1;

    // Leave a full block for the last XTS unit.
    private static int NextSize(int remaining) =>
        remaining <= UnitSize ? remaining : Math.Min(UnitSize, remaining - BlockSize);
}
