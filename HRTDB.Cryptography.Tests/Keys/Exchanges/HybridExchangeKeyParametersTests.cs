using HRTDB.Cryptography.Keys;
using HRTDB.Cryptography.Keys.Exchanges;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys.Exchanges;

public sealed class HybridExchangeKeyParametersTests
{
    [Fact]
    public void FromPublicKey_RoundTripsAndPrivateKeyIsSingleUse()
    {
        var generator = new HybridExchangeKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridExchangeKeyGenerator.DhBits));
        var pair = generator.GenerateKeyPair();
        var original = (HybridExchangeKeyParameters)pair.Public;
        var encoded = original.ExportPublicKey();
        var restored = HybridExchangeKeyParameters.FromPublicKey(encoded);
        encoded[0] ^= 1;

        Assert.Equal(original, restored);
        Assert.Equal(original.GetHashCode(), restored.GetHashCode());
        Assert.NotEqual(encoded, restored.ExportPublicKey());
        Assert.Throws<ArgumentException>(() => HybridExchangeKeyParameters.FromPublicKey(new byte[1]));
        var invalidDh = original.ExportPublicKey();
        Array.Clear(invalidDh, P384KeyEncoding.PublicKeySize, HybridExchangeKeyParameters.DhSize);
        Assert.Throws<ArgumentException>(() => HybridExchangeKeyParameters.FromPublicKey(invalidDh));
        var privateKey = (HybridExchangeKeyParameters)pair.Private;
        privateKey.Consume();
        Assert.Throws<InvalidOperationException>(privateKey.Consume);
    }
}
