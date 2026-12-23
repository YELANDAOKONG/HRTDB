using System.Security.Cryptography;
using HRTDB.Cryptography.Keys;

namespace HRTDB.Cryptography.Tests.Keys;

public sealed class EcKeyEncodingTests
{
    [Fact]
    public void EncodeAndDecode_PreservesUncompressedPoint()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var point = ecdsa.ExportParameters(false).Q;
        var expectedLength = 1 + point.X!.Length + point.Y!.Length;
        var encoded = new byte[expectedLength];

        EcKeyEncoding.Encode(point, encoded, point.X.Length);
        var decoded = EcKeyEncoding.Decode(encoded, ECCurve.NamedCurves.nistP256, point.X.Length);

        Assert.Equal(point.X, decoded.Q.X);
        Assert.Equal(point.Y, decoded.Q.Y);
        Assert.Throws<CryptographicException>(() => EcKeyEncoding.Decode(encoded.AsSpan(1), ECCurve.NamedCurves.nistP256, point.X.Length));
        Assert.Throws<ArgumentException>(() => EcKeyEncoding.Encode(point, new byte[encoded.Length - 1], point.X.Length));
        Assert.Throws<CryptographicException>(() => EcKeyEncoding.Encode(
            new ECPoint { X = [0], Y = [0] }, new byte[encoded.Length], point.X.Length));
        Assert.False(EcKeyEncoding.IsUncompressedPoint(encoded.AsSpan(1), point.X.Length));
    }
}
