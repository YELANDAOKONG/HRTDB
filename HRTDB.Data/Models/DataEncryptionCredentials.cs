using System.Text;

namespace HRTDB.Data.Models;

public sealed class DataEncryptionCredentials
{
    private readonly byte[]? _keyMaterial;

    private DataEncryptionCredentials(string? password, byte[]? keyMaterial)
    {
        Password = password;
        _keyMaterial = keyMaterial;
    }

    internal string? Password { get; }

    public static DataEncryptionCredentials FromPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return new DataEncryptionCredentials(password, null);
    }

    public static DataEncryptionCredentials FromKey(ReadOnlySpan<byte> keyMaterial)
    {
        if (keyMaterial.Length < 32)
        {
            throw new ArgumentException("The external encryption key must contain at least 32 bytes.", nameof(keyMaterial));
        }

        return new DataEncryptionCredentials(null, keyMaterial.ToArray());
    }

    internal bool IsPassword => Password is not null;

    internal byte[] GetKeyMaterial()
    {
        if (_keyMaterial is null)
        {
            throw new InvalidOperationException("External key material is not configured.");
        }

        return _keyMaterial.ToArray();
    }

    internal byte[] GetPasswordBytes() => Encoding.UTF8.GetBytes(Password!);
}
