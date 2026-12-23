using System.Security.Cryptography;
using HRTDB.Cryptography.Keys;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class P256KeyEncodingTests
{
    [Fact]
    public void EncodeAndDecode_RoundTripGeneratedKey()
    {
        using var ecdsa = ECDsa.Create(P256KeyEncoding.Curve);
        var point = ecdsa.ExportParameters(false).Q;
        var encoded = new byte[P256KeyEncoding.PublicKeySize];

        P256KeyEncoding.Encode(point, encoded);
        var decoded = P256KeyEncoding.Decode(encoded);

        Assert.True(P256KeyEncoding.IsExpectedCurve(decoded.Curve));
        Assert.Equal(point.X, decoded.Q.X);
        Assert.Equal(point.Y, decoded.Q.Y);
        Assert.False(P256KeyEncoding.IsExpectedCurve(ECCurve.NamedCurves.nistP384));
        Assert.Throws<CryptographicException>(() => P256KeyEncoding.Decode(encoded.AsSpan(1)));
        Assert.Throws<ArgumentException>(() => P256KeyEncoding.Encode(point, new byte[P256KeyEncoding.PublicKeySize - 1]));
    }
}
