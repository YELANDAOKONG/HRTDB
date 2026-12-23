using System.Security.Cryptography;
using HRTDB.Cryptography.Keys;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P384KeyEncodingTests
{
    [Fact]
    public void DotNetPointAndBouncyCastleKey_RoundTrip()
    {
        using var ecdsa = ECDsa.Create(P384KeyEncoding.Curve);
        var point = ecdsa.ExportParameters(false).Q;
        var encoded = new byte[P384KeyEncoding.PublicKeySize];
        P384KeyEncoding.Encode(point, encoded);
        var decoded = P384KeyEncoding.Decode(encoded);
        var pair = P384KeyGenerator.Generate(new SecureRandom());
        var bouncyEncoded = P384KeyEncoding.EncodePublicKey((ECPublicKeyParameters)pair.Public);

        Assert.True(P384KeyEncoding.IsExpectedCurve(decoded.Curve));
        Assert.Equal(point.X, decoded.Q.X);
        Assert.Equal(point.Y, decoded.Q.Y);
        Assert.Equal(P384KeyEncoding.PublicKeySize, bouncyEncoded.Length);
        Assert.IsType<ECPublicKeyParameters>(P384KeyEncoding.DecodePublicKey(bouncyEncoded));
        Assert.False(P384KeyEncoding.IsExpectedCurve(ECCurve.NamedCurves.nistP256));
        Assert.Throws<ArgumentException>(() => P384KeyEncoding.DecodePublicKey(new byte[P384KeyEncoding.PublicKeySize - 1]));
        Assert.Throws<ArgumentException>(() => P384KeyEncoding.EncodePublicKey(
            (ECPublicKeyParameters)P256KeyGenerator.Generate(new SecureRandom()).Public));
        Assert.Throws<CryptographicException>(() => P384KeyEncoding.Decode(new byte[P384KeyEncoding.PublicKeySize - 1]));
    }
}
