using System.Security.Cryptography;

using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class EntropyKeyDerivationTests
{
    [Fact]
    public void DeriveKey_WithSaltAndInfo_MatchesDotNetSha512()
    {
        const int outputLength = 80;
        var input = "test key material"u8.ToArray();
        var salt = "test salt"u8.ToArray();
        var info = "test context"u8.ToArray();
        var expected = HKDF.DeriveKey(HashAlgorithmName.SHA512, input, outputLength, salt, info);

        Assert.Equal(expected, EntropyKeyDerivation.DeriveKey(input, outputLength, salt, info));
    }

    [Fact]
    public void DeriveKey_WithoutSaltOrInfo_MatchesDotNetSha512()
    {
        const int outputLength = 80;
        var input = "test key material"u8.ToArray();
        var expected = HKDF.DeriveKey(HashAlgorithmName.SHA512, input, outputLength);

        Assert.Equal(expected, EntropyKeyDerivation.DeriveKey(input, outputLength));
    }

    [Fact]
    public void DeriveKey_AtRfcLimit_MatchesDotNetAndRejectsLargerOutput()
    {
        const int maximumLength = 255 * 64;
        var input = "test key material"u8.ToArray();
        var salt = "test salt"u8.ToArray();
        var info = "test context"u8.ToArray();
        var expected = HKDF.DeriveKey(HashAlgorithmName.SHA512, input, maximumLength, salt, info);
        var output = new byte[maximumLength + 2];
        Array.Fill(output, (byte)0xff);

        EntropyKeyDerivation.DeriveKey(input, output.AsSpan(1, maximumLength), salt, info);

        Assert.Equal(expected, output[1..^1]);
        Assert.Equal(0xff, output[0]);
        Assert.Equal(0xff, output[^1]);
        Assert.Throws<ArgumentOutOfRangeException>("outputLength",
            () => EntropyKeyDerivation.DeriveKey(input, maximumLength + 1));
        Assert.Throws<ArgumentOutOfRangeException>("output", () => EntropyKeyDerivation.DeriveKey(input, output));
    }

    [Fact]
    public void DeriveKey_RejectsNegativeLengthAndAllowsEmptyOutput()
    {
        Assert.Throws<ArgumentOutOfRangeException>("outputLength",
            () => EntropyKeyDerivation.DeriveKey("ikm"u8, -1));
        Assert.Empty(EntropyKeyDerivation.DeriveKey("ikm"u8, 0));
        EntropyKeyDerivation.DeriveKey("ikm"u8, Span<byte>.Empty);
    }
}
