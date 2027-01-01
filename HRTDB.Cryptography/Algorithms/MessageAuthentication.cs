using System.Security.Cryptography;

using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Macs;
using Org.BouncyCastle.Crypto.Parameters;

namespace HRTDB.Cryptography.Algorithms;

/// <summary>Computes and verifies full-length HMAC-SHA-512 tags.</summary>
public static class MessageAuthentication
{
    public const int TagLength = 64;

    public static byte[] ComputeTag(ReadOnlySpan<byte> key, ReadOnlySpan<byte> message)
    {
        var tag = new byte[TagLength];
        ComputeTag(key, message, tag);
        return tag;
    }

    /// <summary>Writes the tag into the first 64 bytes of the output.</summary>
    public static void ComputeTag(ReadOnlySpan<byte> key, ReadOnlySpan<byte> message, Span<byte> output)
    {
        if (output.Length < TagLength)
        {
            throw new ArgumentException($"Output must hold at least {TagLength} bytes.", nameof(output));
        }

        var mac = new HMac(new Sha512Digest());
        mac.Init(new KeyParameter(key));
        mac.BlockUpdate(message);
        mac.DoFinal(output);
    }

    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> message, ReadOnlySpan<byte> tag)
    {
        if (tag.Length != TagLength)
        {
            return false;
        }

        Span<byte> expected = stackalloc byte[TagLength];
        ComputeTag(key, message, expected);
        return CryptographicOperations.FixedTimeEquals(expected, tag);
    }
}
