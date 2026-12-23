using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class PasswordKeyDerivationTests
{
    [Fact]
    public void DeriveKey_MatchesArgon2idVersion13WithFixedCosts()
    {
        var password = "test password"u8.ToArray();
        var salt = "0123456789abcdef"u8.ToArray();
        var expected = new byte[32];
        var reference = new Argon2BytesGenerator();
        reference.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithMemoryAsKB(65_536)
            .WithIterations(3)
            .WithParallelism(4)
            .WithSalt(salt)
            .Build());
        reference.GenerateBytes(password, expected);

        Assert.Equal(expected, PasswordKeyDerivation.DeriveKey(password, salt, expected.Length));
    }

    [Fact]
    public void GenerateSalt_ProducesFreshSaltsThatCanBeReusedForDerivation()
    {
        const int outputLength = 24;
        var salt = PasswordKeyDerivation.GenerateSalt();
        var otherSalt = PasswordKeyDerivation.GenerateSalt();
        var key = PasswordKeyDerivation.DeriveKey("test password"u8, salt, outputLength);

        Assert.Equal(16, salt.Length);
        Assert.Equal(16, otherSalt.Length);
        Assert.NotEqual(salt, otherSalt);
        Assert.Equal(outputLength, key.Length);
        Assert.Equal(key, PasswordKeyDerivation.DeriveKey("test password"u8, salt, outputLength));
        Assert.NotEqual(key, PasswordKeyDerivation.DeriveKey("test password"u8, otherSalt, outputLength));
    }

    [Fact]
    public void DeriveKey_RejectsInvalidSaltAndOutputLength()
    {
        Assert.Throws<ArgumentException>("salt", () => PasswordKeyDerivation.DeriveKey("password"u8, "short"u8, 32));
        Assert.Throws<ArgumentOutOfRangeException>("outputLength",
            () => PasswordKeyDerivation.DeriveKey("password"u8, "somesalt"u8, 3));
        Assert.Throws<ArgumentOutOfRangeException>("outputLength",
            () => PasswordKeyDerivation.DeriveKey("password"u8, "somesalt"u8, int.MaxValue));
    }
}
