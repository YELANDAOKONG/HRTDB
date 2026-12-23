using HRTDB.Cryptography.Keys;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P384KeyGeneratorTests
{
    [Fact]
    public void Generate_ReturnsP384KeyPair()
    {
        var pair = P384KeyGenerator.Generate(new SecureRandom());

        Assert.IsType<ECPublicKeyParameters>(pair.Public);
        Assert.IsType<ECPrivateKeyParameters>(pair.Private);
        Assert.Equal(P384KeyEncoding.PublicKeySize,
            P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)pair.Public).Length);
    }
}
