using HRTDB.Cryptography.Keys.Signatures;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys.Signatures;

public sealed class HybridSignatureKeyGeneratorTests
{
    [Fact]
    public void GenerateKeyPair_UsesRequiredStrengthAndExportsMatchingPublicKey()
    {
        var generator = new HybridSignatureKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits));
        var pair = generator.GenerateKeyPair();

        Assert.False(pair.Public.IsPrivate);
        Assert.True(pair.Private.IsPrivate);
        Assert.Equal(HybridSignatureKeyParameters.PublicKeyLength,
            ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey().Length);
        Assert.Throws<ArgumentException>(() => generator.Init(
            new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits - 1)));
    }
}
