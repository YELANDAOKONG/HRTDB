using HRTDB.Cryptography.Keys;
using HRTDB.Cryptography.Keys.Signatures;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys.Signatures;

public sealed class HybridSignatureKeyParametersTests
{
    [Fact]
    public void FromPublicKey_RoundTripsAndRejectsInvalidLengths()
    {
        var generator = new HybridSignatureKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits));
        var pair = generator.GenerateKeyPair();
        var original = (HybridSignatureKeyParameters)pair.Public;
        var encoded = original.ExportPublicKey();
        var restored = HybridSignatureKeyParameters.FromPublicKey(encoded);
        var invalidModulus = original.ExportPublicKey();
        Array.Clear(invalidModulus, P384KeyEncoding.PublicKeySize, HybridSignatureKeyParameters.RsaSize);

        Assert.Equal(original, restored);
        Assert.Equal(original.GetHashCode(), restored.GetHashCode());
        Assert.Throws<ArgumentException>(() => HybridSignatureKeyParameters.FromPublicKey(new byte[1]));
        Assert.Throws<ArgumentException>(() => HybridSignatureKeyParameters.FromPublicKey(invalidModulus));
        encoded[0] ^= 1;
        Assert.Equal(original, restored);
        Assert.False(restored.IsPrivate);
        Assert.True(pair.Private.IsPrivate);
    }
}
