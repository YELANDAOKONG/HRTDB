using System.Buffers;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace HRTDB.Cryptography.Algorithms;

public sealed class StorageEncryption : BufferedCipherBase, IDisposable
{
    private const int CipherKeySize = 32;
    private const int BlockSize = 16;
    private const int XtsKeySize = 2 * CipherKeySize;
    private const int MaximumDataUnitSize = 1 << 24;
    public const int KeyLength = 2 * XtsKeySize;

    private readonly ArrayBufferWriter<byte> _input = new();
    private byte[]? _key;
    private byte[]? _tweak;
    private bool _encrypt;
    private bool _disposed;

    public override string AlgorithmName => "AES-256-XTS/Twofish-256-XTS";

    public override void Init(bool forEncryption, ICipherParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ClearKeyMaterial();
        Reset();

        if (parameters is not ParametersWithIV { Parameters: KeyParameter key } withIv
            || key.KeyLength != KeyLength || withIv.GetIV().Length != BlockSize)
        {
            throw new ArgumentException("Expected a 128-byte key and a 16-byte data-unit tweak.", nameof(parameters));
        }

        _key = key.GetKey();
        _tweak = withIv.GetIV();
        _encrypt = forEncryption;
    }

    public override int GetBlockSize() => BlockSize;

    public override int GetOutputSize(int inputLen)
    {
        EnsureInitialized();
        ArgumentOutOfRangeException.ThrowIfNegative(inputLen);
        return checked(_input.WrittenCount + inputLen);
    }

    public override int GetUpdateOutputSize(int inputLen)
    {
        EnsureInitialized();
        ArgumentOutOfRangeException.ThrowIfNegative(inputLen);
        return 0;
    }

    public override byte[] ProcessByte(byte input)
    {
        EnsureInitialized();
        _input.Write([input]);
        return [];
    }

    public override byte[] ProcessBytes(byte[] input, int inOff, int length)
    {
        ArgumentNullException.ThrowIfNull(input);
        EnsureInitialized();
        _input.Write(input.AsSpan(inOff, length));
        return [];
    }

    public override int ProcessBytes(ReadOnlySpan<byte> input, Span<byte> output)
    {
        EnsureInitialized();
        _input.Write(input);
        return 0;
    }

    public override int ProcessByte(byte input, Span<byte> output)
    {
        EnsureInitialized();
        _input.Write([input]);
        return 0;
    }

    public override byte[] DoFinal()
    {
        var result = new byte[GetOutputSize(0)];
        var written = DoFinal(result.AsSpan());
        return result.AsSpan(0, written).ToArray();
    }

    public override byte[] DoFinal(byte[] input, int inOff, int length)
    {
        ArgumentNullException.ThrowIfNull(input);
        EnsureInitialized();
        _input.Write(input.AsSpan(inOff, length));
        return DoFinal();
    }

    public override int DoFinal(Span<byte> output)
    {
        EnsureInitialized();
        var size = GetOutputSize(0);
        if (output.Length < size)
        {
            throw new OutputLengthException("Output buffer is too short.");
        }

        var result = Transform(_key!, _tweak!, _input.WrittenSpan, _encrypt);
        try
        {
            result.CopyTo(output);
            return result.Length;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(result);
            Reset();
        }
    }

    public override void Reset()
    {
        CryptographicOperations.ZeroMemory(_input.GetSpan(_input.WrittenCount)[.._input.WrittenCount]);
        _input.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Reset();
        ClearKeyMaterial();
        _disposed = true;
    }

    public static byte[] GenerateKey() => RandomNumberGenerator.GetBytes(KeyLength);

    public static byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> tweak, ReadOnlySpan<byte> plaintext)
    {
        ValidateKeyAndTweak(key, tweak);
        return Transform(key, tweak, plaintext, true);
    }

    public static byte[] Decrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> tweak, ReadOnlySpan<byte> ciphertext)
    {
        ValidateKeyAndTweak(key, tweak);
        return Transform(key, tweak, ciphertext, false);
    }

    private static byte[] Transform(ReadOnlySpan<byte> key, ReadOnlySpan<byte> initialTweak,
        ReadOnlySpan<byte> input, bool encrypt)
    {
        if (input.Length < BlockSize || input.Length > MaximumDataUnitSize)
        {
            throw new ArgumentException("An XTS data unit must be between 16 bytes and 16 MiB.", nameof(input));
        }

        if (encrypt)
        {
            var intermediate = XtsTransform(new TwofishEngine(), new TwofishEngine(),
                key[XtsKeySize..], initialTweak, input, true);
            try
            {
                return XtsTransform(new AesEngine(), new AesEngine(),
                    key[..XtsKeySize], initialTweak, intermediate, true);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(intermediate);
            }
        }

        var outerPlaintext = XtsTransform(new AesEngine(), new AesEngine(),
            key[..XtsKeySize], initialTweak, input, false);
        try
        {
            return XtsTransform(new TwofishEngine(), new TwofishEngine(),
                key[XtsKeySize..], initialTweak, outerPlaintext, false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(outerPlaintext);
        }
    }

    private static byte[] XtsTransform(IBlockCipher dataCipher, IBlockCipher tweakCipher,
        ReadOnlySpan<byte> key, ReadOnlySpan<byte> initialTweak, ReadOnlySpan<byte> input, bool encrypt)
    {
        dataCipher.Init(encrypt, new KeyParameter(key[..CipherKeySize]));
        tweakCipher.Init(true, new KeyParameter(key[CipherKeySize..]));

        Span<byte> tweak = stackalloc byte[BlockSize];
        tweakCipher.ProcessBlock(initialTweak, tweak);
        var output = new byte[input.Length];
        var fullBlockCount = input.Length / BlockSize;
        var partialBlockSize = input.Length % BlockSize;
        var ordinaryBlockCount = partialBlockSize == 0 ? fullBlockCount : fullBlockCount - 1;

        for (var blockIndex = 0; blockIndex < ordinaryBlockCount; blockIndex++)
        {
            XorTransform(dataCipher, input.Slice(blockIndex * BlockSize, BlockSize),
                output.AsSpan(blockIndex * BlockSize, BlockSize), tweak);
            MultiplyByX(tweak);
        }

        if (partialBlockSize == 0)
        {
            return output;
        }

        var lastFullOffset = ordinaryBlockCount * BlockSize;
        var partialOffset = fullBlockCount * BlockSize;
        Span<byte> nextTweak = stackalloc byte[BlockSize];
        tweak.CopyTo(nextTweak);
        MultiplyByX(nextTweak);

        Span<byte> block = stackalloc byte[BlockSize];
        if (encrypt)
        {
            XorTransform(dataCipher, input.Slice(lastFullOffset, BlockSize), block, tweak);
            block[..partialBlockSize].CopyTo(output.AsSpan(partialOffset));
            Span<byte> stolenBlock = stackalloc byte[BlockSize];
            input.Slice(partialOffset, partialBlockSize).CopyTo(stolenBlock);
            block[partialBlockSize..].CopyTo(stolenBlock[partialBlockSize..]);
            XorTransform(dataCipher, stolenBlock, output.AsSpan(lastFullOffset, BlockSize), nextTweak);
            CryptographicOperations.ZeroMemory(stolenBlock);
        }
        else
        {
            XorTransform(dataCipher, input.Slice(lastFullOffset, BlockSize), block, nextTweak);
            block[..partialBlockSize].CopyTo(output.AsSpan(partialOffset));
            Span<byte> stolenBlock = stackalloc byte[BlockSize];
            input.Slice(partialOffset, partialBlockSize).CopyTo(stolenBlock);
            block[partialBlockSize..].CopyTo(stolenBlock[partialBlockSize..]);
            XorTransform(dataCipher, stolenBlock, output.AsSpan(lastFullOffset, BlockSize), tweak);
            CryptographicOperations.ZeroMemory(stolenBlock);
        }

        CryptographicOperations.ZeroMemory(block);
        CryptographicOperations.ZeroMemory(tweak);
        CryptographicOperations.ZeroMemory(nextTweak);
        return output;
    }

    private static void XorTransform(IBlockCipher cipher, ReadOnlySpan<byte> input,
        Span<byte> output, ReadOnlySpan<byte> tweak)
    {
        Span<byte> block = stackalloc byte[BlockSize];
        for (var i = 0; i < BlockSize; i++)
        {
            block[i] = (byte)(input[i] ^ tweak[i]);
        }

        cipher.ProcessBlock(block, output);
        for (var i = 0; i < BlockSize; i++)
        {
            output[i] ^= tweak[i];
        }

        CryptographicOperations.ZeroMemory(block);
    }

    private static void MultiplyByX(Span<byte> tweak)
    {
        var carry = 0;
        for (var i = 0; i < BlockSize; i++)
        {
            var nextCarry = tweak[i] >> 7;
            tweak[i] = (byte)((tweak[i] << 1) | carry);
            carry = nextCarry;
        }

        if (carry != 0)
        {
            tweak[0] ^= 0x87;
        }
    }

    private static void ValidateKeyAndTweak(ReadOnlySpan<byte> key, ReadOnlySpan<byte> tweak)
    {
        if (key.Length != KeyLength)
        {
            throw new ArgumentException("Expected a 128-byte key containing independent AES-256 and Twofish-256 XTS keys.", nameof(key));
        }

        if (tweak.Length != BlockSize)
        {
            throw new ArgumentException("The data-unit tweak must be 16 bytes.", nameof(tweak));
        }
    }

    private void EnsureInitialized()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_key is null || _tweak is null)
        {
            throw new InvalidOperationException("Initialize the cipher before use.");
        }
    }

    private void ClearKeyMaterial()
    {
        if (_key is not null)
        {
            CryptographicOperations.ZeroMemory(_key);
            _key = null;
        }

        if (_tweak is not null)
        {
            CryptographicOperations.ZeroMemory(_tweak);
            _tweak = null;
        }
    }
}
