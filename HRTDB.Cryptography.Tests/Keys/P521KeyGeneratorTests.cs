using HRTDB.Cryptography.Keys;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P521KeyGeneratorTests
{
    [Fact]
    public void Generate_ReturnsP521KeyPair()
    {
        var pair = P521KeyGenerator.Generate(new SecureRandom());

        Assert.IsType<ECPublicKeyParameters>(pair.Public);
        Assert.IsType<ECPrivateKeyParameters>(pair.Private);
        Assert.Equal(521, ((ECPublicKeyParameters)pair.Public).Parameters.Curve.FieldSize);
    }
}
