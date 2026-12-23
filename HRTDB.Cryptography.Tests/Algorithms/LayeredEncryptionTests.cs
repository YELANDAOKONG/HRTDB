using System.Security.Cryptography;
using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class LayeredEncryptionTests
{
    [Fact]
    public void EncryptAndDecrypt_RoundTripWithAssociatedData()
    {
        var key = LayeredEncryption.GenerateKey();
        var plaintext = "medical data"u8.ToArray();
        var associatedData = "record-id"u8.ToArray();
        var ciphertext = LayeredEncryption.Encrypt(key, plaintext, associatedData);

        Assert.Equal(LayeredEncryption.KeyLength, key.Length);
        Assert.Equal(LayeredEncryption.Overhead + plaintext.Length, ciphertext.Length);
        Assert.Equal(plaintext, LayeredEncryption.Decrypt(key, ciphertext, associatedData));
        ciphertext[^1] ^= 1;
        Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(key, ciphertext, associatedData));
    }

    [Fact]
    public void Init_RejectsIncorrectKeyLength()
    {
        using var cipher = new LayeredEncryption();

        Assert.Throws<ArgumentException>(() => cipher.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(new byte[1])));
    }

    [Fact]
    public void BufferedCipher_AuthenticatesAadAndSupportsReset()
    {
        var key = LayeredEncryption.GenerateKey();
        var plaintext = "buffered record"u8.ToArray();
        var aad = "associated"u8.ToArray();
        using var cipher = new LayeredEncryption();
        cipher.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        cipher.ProcessAadBytes(aad);
        Assert.Equal(0, cipher.ProcessBytes(plaintext, 0, plaintext.Length, new byte[0], 0));
        var ciphertext = new byte[cipher.GetOutputSize(0)];
        var written = cipher.DoFinal(ciphertext, 0);
        Assert.Equal(ciphertext.Length, written);
        Assert.Equal(ciphertext[^16..], cipher.GetMac());
        cipher.Init(false, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        cipher.ProcessAadBytes("wrong"u8);
        Assert.Throws<Org.BouncyCastle.Crypto.InvalidCipherTextException>(() => cipher.DoFinal(new byte[plaintext.Length], 0));

        cipher.Init(false, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        cipher.Reset();
        Assert.Empty(cipher.GetMac());
        Assert.Equal(0, cipher.GetOutputSize(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => cipher.GetOutputSize(-1));
        Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(key, new byte[LayeredEncryption.Overhead - 1]));
        Assert.Throws<ArgumentException>(() => LayeredEncryption.Encrypt(new byte[1], plaintext));
        Assert.Throws<CryptographicException>(() => LayeredEncryption.Decrypt(key, ciphertext, "wrong"u8));
    }
}
