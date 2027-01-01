using System.Security.Cryptography;
using System.Text;

using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Entities.Encryption;

internal sealed class StoreKeys : IDisposable
{
    private readonly byte[] _root;
    private readonly byte[] _storage;
    private bool _disposed;

    internal StoreKeys(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt)
    {
        _root = PasswordKeyDerivation.DeriveKey(password, salt, MessageAuthentication.TagLength);
        _storage = EntropyKeyDerivation.DeriveKey(_root, StorageEncryption.KeyLength, info: "HRTDB storage"u8);
    }

    internal ReadOnlySpan<byte> Storage
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _storage;
        }
    }

    internal byte[] Tag(string purpose, ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var key = EntropyKeyDerivation.DeriveKey(_root, MessageAuthentication.TagLength,
            info: Encoding.UTF8.GetBytes(purpose));
        try
        {
            return MessageAuthentication.ComputeTag(key, data);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        CryptographicOperations.ZeroMemory(_storage);
        CryptographicOperations.ZeroMemory(_root);
    }
}
