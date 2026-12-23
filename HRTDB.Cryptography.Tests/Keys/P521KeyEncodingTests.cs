using System.Security.Cryptography;
using HRTDB.Cryptography.Keys;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P521KeyEncodingTests
{
    [Fact]
    public void EncodeAndDecode_PreservesP521PointAndRejectsHighCoordinateBits()
    {
        using var ecdsa = ECDsa.Create(P521KeyEncoding.Curve);
        var point = ecdsa.ExportParameters(false).Q;
        var encoded = new byte[P521KeyEncoding.PublicKeySize];

        P521KeyEncoding.Encode(point, encoded);
        var decoded = P521KeyEncoding.Decode(encoded);
        var invalid = encoded.ToArray();
        invalid[1] |= 0x80;

        Assert.True(P521KeyEncoding.IsExpectedCurve(decoded.Curve));
        Assert.Equal(point.X, decoded.Q.X);
        Assert.Equal(point.Y, decoded.Q.Y);
        Assert.Throws<CryptographicException>(() => P521KeyEncoding.Decode(invalid));
        Assert.False(P521KeyEncoding.IsExpectedCurve(ECCurve.NamedCurves.nistP384));
        Assert.Throws<ArgumentException>(() => P521KeyEncoding.Encode(point, new byte[P521KeyEncoding.PublicKeySize - 1]));
        Assert.Throws<CryptographicException>(() => P521KeyEncoding.Decode(encoded.AsSpan(1)));
    }
}
