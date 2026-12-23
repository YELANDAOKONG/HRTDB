using System.Security.Cryptography;

using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace HRTDB.Cryptography.Algorithms;

/// <summary>Derives keys from high-entropy keying material using RFC 5869 HKDF with SHA-512.</summary>
public static class EntropyKeyDerivation
{
    private const int DigestLength = 64;
    private const int MaximumOutputLength = 255 * DigestLength;

    /// <summary>Returns a derived key of the requested length.</summary>
    /// <remarks>An empty salt uses the RFC 5869 default; an empty info adds no application context.</remarks>
    public static byte[] DeriveKey(ReadOnlySpan<byte> inputKeyMaterial, int outputLength,
        ReadOnlySpan<byte> salt = default, ReadOnlySpan<byte> info = default)
    {
        ValidateOutputLength(outputLength, nameof(outputLength));
        var output = new byte[outputLength];
        GenerateKey(inputKeyMaterial, output, salt, info);
        return output;
    }

    /// <summary>Fills the output with a derived key.</summary>
    /// <remarks>An empty salt uses the RFC 5869 default; an empty info adds no application context.</remarks>
    public static void DeriveKey(ReadOnlySpan<byte> inputKeyMaterial, Span<byte> output,
        ReadOnlySpan<byte> salt = default, ReadOnlySpan<byte> info = default)
    {
        ValidateOutputLength(output.Length, nameof(output));
        GenerateKey(inputKeyMaterial, output, salt, info);
    }

    private static void ValidateOutputLength(int length, string parameterName)
    {
        if (length is < 0 or > MaximumOutputLength)
        {
            throw new ArgumentOutOfRangeException(parameterName,
                $"Output length must be between 0 and {MaximumOutputLength} bytes.");
        }
    }

    private static void GenerateKey(ReadOnlySpan<byte> inputKeyMaterial, Span<byte> output,
        ReadOnlySpan<byte> salt, ReadOnlySpan<byte> info)
    {
        if (output.IsEmpty)
        {
            return;
        }

        var input = inputKeyMaterial.ToArray();
        try
        {
            var generator = new HkdfBytesGenerator(new Sha512Digest());
            generator.Init(new HkdfParameters(input, salt.IsEmpty ? null : salt.ToArray(), info.ToArray()));
            generator.GenerateBytes(output);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }
}
