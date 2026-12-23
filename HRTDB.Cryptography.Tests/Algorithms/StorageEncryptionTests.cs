using HRTDB.Cryptography.Algorithms;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class StorageEncryptionTests
{
    private const int MaximumDataUnitSize = 16 * 1024 * 1024;

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(512)]
    public void EncryptAndDecrypt_RoundTripDataUnit(int length)
    {
        var key = StorageEncryption.GenerateKey();
        var tweak = new byte[16];
        tweak[0] = 9;
        var plaintext = Enumerable.Range(0, length).Select(value => (byte)value).ToArray();
        var ciphertext = StorageEncryption.Encrypt(key, tweak, plaintext);

        Assert.Equal(length, ciphertext.Length);
        Assert.NotEqual(plaintext, ciphertext);
        Assert.Equal(plaintext, StorageEncryption.Decrypt(key, tweak, ciphertext));
    }

    [Fact]
    public void Encrypt_UsesTwofishXtsInsideAesXts()
    {
        var key = StorageEncryption.GenerateKey();
        var tweak = Enumerable.Range(0, 16).Select(value => (byte)value).ToArray();
        var plaintext = Enumerable.Range(16, 16).Select(value => (byte)value).ToArray();
        var twofishResult = EncryptSingleBlockXts(
            new TwofishEngine(), new TwofishEngine(), key.AsSpan(64, 64), tweak, plaintext);
        var expected = EncryptSingleBlockXts(
            new AesEngine(), new AesEngine(), key.AsSpan(0, 64), tweak, twofishResult);

        Assert.Equal("AES-256-XTS/Twofish-256-XTS", new StorageEncryption().AlgorithmName);
        Assert.Equal(expected, StorageEncryption.Encrypt(key, tweak, plaintext));
    }

    [Fact]
    public void BufferedCipher_ProcessesDataAtFinalAndRetainsDataUnitTweak()
    {
        var key = StorageEncryption.GenerateKey();
        var tweak = new byte[16];
        var plaintext = Enumerable.Range(0, 49).Select(value => (byte)value).ToArray();
        using var cipher = new StorageEncryption();
        cipher.Init(true, new ParametersWithIV(new KeyParameter(key), tweak));
        Assert.Empty(cipher.ProcessBytes(plaintext, 0, plaintext.Length));
        var ciphertext = cipher.DoFinal();
        cipher.Init(false, new ParametersWithIV(new KeyParameter(key), tweak));
        var decrypted = cipher.DoFinal(ciphertext);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Encrypt_RejectsInvalidKeyTweakAndDataUnitLength()
    {
        Assert.Throws<ArgumentException>(() => StorageEncryption.Encrypt(new byte[1], new byte[16], new byte[16]));
        Assert.Throws<ArgumentException>(() => StorageEncryption.Encrypt(new byte[StorageEncryption.KeyLength], new byte[15], new byte[16]));
        Assert.Throws<ArgumentException>(() => StorageEncryption.Encrypt(new byte[StorageEncryption.KeyLength], new byte[16], new byte[15]));
    }

    [Fact]
    public void Encrypt_IsDeterministicPerDataUnitAndSupportsMaximumLength()
    {
        var key = StorageEncryption.GenerateKey();
        var tweak = new byte[16];
        var plaintext = new byte[MaximumDataUnitSize];
        plaintext[0] = 1;
        var first = StorageEncryption.Encrypt(key, tweak, plaintext);
        var second = StorageEncryption.Encrypt(key, tweak, plaintext);
        var differentDataUnit = StorageEncryption.Encrypt(key, [.. tweak.AsSpan(0, 15), 1], plaintext);

        Assert.Equal(first, second);
        Assert.NotEqual(first, differentDataUnit);
        Assert.Equal(plaintext, StorageEncryption.Decrypt(key, tweak, first));
        Assert.Throws<ArgumentException>(() => StorageEncryption.Encrypt(
            key, tweak, new byte[MaximumDataUnitSize + 1]));
    }

    [Fact]
    public void BufferedCipher_ValidatesInitializationOutputAndDisposal()
    {
        var key = StorageEncryption.GenerateKey();
        using var cipher = new StorageEncryption();
        Assert.Throws<InvalidOperationException>(() => cipher.GetOutputSize(1));
        Assert.Throws<ArgumentException>(() => cipher.Init(true, new KeyParameter(new byte[StorageEncryption.KeyLength])));
        Assert.Throws<ArgumentException>(() => cipher.Init(true,
            new ParametersWithIV(new KeyParameter(key), new byte[15])));
        cipher.Init(true, new ParametersWithIV(new KeyParameter(key), new byte[16]));
        Assert.Throws<ArgumentException>(cipher.DoFinal);
        cipher.Init(true, new ParametersWithIV(new KeyParameter(key), new byte[16]));
        cipher.ProcessBytes(new byte[16], 0, 16);
        Assert.Throws<Org.BouncyCastle.Crypto.DataLengthException>(() => cipher.DoFinal(new byte[15], 0));
        cipher.Init(true, new ParametersWithIV(new KeyParameter(key), new byte[16]));
        cipher.ProcessBytes(new byte[16], 0, 16);
        var output = new byte[16];
        Assert.Equal(16, cipher.DoFinal(output, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => cipher.GetOutputSize(-1));

        cipher.Dispose();

        Assert.Throws<ObjectDisposedException>(() => cipher.Init(true,
            new ParametersWithIV(new KeyParameter(key), new byte[16])));
    }

    private static byte[] EncryptSingleBlockXts(IBlockCipher dataCipher, IBlockCipher tweakCipher,
        ReadOnlySpan<byte> key, ReadOnlySpan<byte> tweak, ReadOnlySpan<byte> plaintext)
    {
        dataCipher.Init(true, new KeyParameter(key[..32]));
        tweakCipher.Init(true, new KeyParameter(key[32..]));
        Span<byte> encryptedTweak = stackalloc byte[16];
        Span<byte> mixedBlock = stackalloc byte[16];
        Span<byte> encryptedBlock = stackalloc byte[16];
        tweakCipher.ProcessBlock(tweak, encryptedTweak);
        for (var index = 0; index < mixedBlock.Length; index++)
        {
            mixedBlock[index] = (byte)(plaintext[index] ^ encryptedTweak[index]);
        }

        dataCipher.ProcessBlock(mixedBlock, encryptedBlock);
        for (var index = 0; index < encryptedBlock.Length; index++)
        {
            encryptedBlock[index] ^= encryptedTweak[index];
        }

        return encryptedBlock.ToArray();
    }
}
