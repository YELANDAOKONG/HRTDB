using HRTDB.Cryptography.Keys.Exchanges;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys.Exchanges;

public sealed class HybridExchangeKeyGeneratorTests
{
    [Fact]
    public void GenerateKeyPair_UsesRequiredStrengthAndExportsMatchingPublicKey()
    {
        var generator = new HybridExchangeKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridExchangeKeyGenerator.DhBits));
        var pair = generator.GenerateKeyPair();

        Assert.False(pair.Public.IsPrivate);
        Assert.True(pair.Private.IsPrivate);
        Assert.Equal(HybridExchangeKeyParameters.PublicKeyLength,
            ((HybridExchangeKeyParameters)pair.Public).ExportPublicKey().Length);
        Assert.Throws<ArgumentException>(() => generator.Init(
            new KeyGenerationParameters(new SecureRandom(), HybridExchangeKeyGenerator.DhBits - 1)));
    }
}
