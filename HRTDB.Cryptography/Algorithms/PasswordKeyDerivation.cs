using System.Security.Cryptography;

using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace HRTDB.Cryptography.Algorithms;

/// <summary>Derives keys using Argon2id v1.3 with 64 MiB, three iterations, and four lanes.</summary>
public static class PasswordKeyDerivation
{
    public const int SaltLength = 16;

    private const int MemoryCostKiB = 64 * 1024;
    private const int Iterations = 3;
    private const int Parallelism = 4;
    private const int MinimumSaltLength = 8;
    private const int MinimumOutputLength = 4;

    /// <summary>Generates a fresh 16-byte salt with the system cryptographic random number generator.</summary>
    public static byte[] GenerateSalt() => RandomNumberGenerator.GetBytes(SaltLength);

    /// <summary>Derives a key of the requested length from password bytes and a salt.</summary>
    /// <remarks>Use a fresh salt for each new key and persist it with the output length for re-derivation.</remarks>
    public static byte[] DeriveKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, int outputLength)
    {
        if (salt.Length < MinimumSaltLength)
        {
            throw new ArgumentException($"Salt must be at least {MinimumSaltLength} bytes.", nameof(salt));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(outputLength, MinimumOutputLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(outputLength, Array.MaxLength);

        var parameters = new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithIterations(Iterations)
            .WithMemoryAsKB(MemoryCostKiB)
            .WithParallelism(Parallelism)
            .WithSalt(salt.ToArray())
            .Build();
        var generator = new Argon2BytesGenerator();
        var output = new byte[outputLength];
        generator.Init(parameters);

        var passwordBytes = password.ToArray();
        try
        {
            generator.GenerateBytes(passwordBytes, output);
            return output;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }
}
