using HRTDB.Cryptography.Keys;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P256KeyGeneratorTests
{
    [Fact]
    public void Generate_ReturnsP256KeyPair()
    {
        var pair = P256KeyGenerator.Generate(new SecureRandom());

        Assert.IsType<ECPublicKeyParameters>(pair.Public);
        Assert.IsType<ECPrivateKeyParameters>(pair.Private);
        Assert.Equal(256, ((ECPublicKeyParameters)pair.Public).Parameters.Curve.FieldSize);
    }
}
