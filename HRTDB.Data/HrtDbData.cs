using System.Security.Cryptography;
using System.Text;

using Newtonsoft.Json.Linq;

using HRTDB.Cryptography.Algorithms;
using HRTDB.Data.Enums;
using HRTDB.Data.Models;
using HRTDB.Data.Serialization;
using HRTDB.Domain.Models;

namespace HRTDB.Data;

public static class HrtDbData
{
    private const string PasswordDerivation = "Argon2id";
    private const string KeyDerivation = "HkdfSha512";
    private const string AadPrefix = "HRTDB DATA\n";
    private const string HkdfInfo = "HRTDB DATA Encryption";
    private const int SaltLength = 16;

    public static byte[] Export(DataSnapshot snapshot, DataFormat format, DataEncryptionCredentials? credentials = null)
    {
        DataSnapshotValidator.Validate(snapshot);
        var plaintext = ProtocolDocumentCodec.Write(snapshot, format);
        if (credentials is null)
        {
            return plaintext;
        }

        try
        {
            var salt = RandomNumberGenerator.GetBytes(SaltLength);
            var method = credentials.IsPassword ? PasswordDerivation : KeyDerivation;
            var key = DeriveKey(credentials, method, salt);
            try
            {
                var aad = BuildAssociatedData(format, EnvelopeVersion.Current, method, salt);
                var ciphertext = LayeredEncryption.Encrypt(key, plaintext, aad);
                return ProtocolDocumentCodec.Write(new DataEncryptionEnvelope
                {
                    EnvelopeVersion = EnvelopeVersion.Current,
                    KeyDerivation = method,
                    Salt = salt,
                    Ciphertext = ciphertext,
                }, format);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public static DataSnapshot Import(byte[] data, DataFormat format, DataEncryptionCredentials? credentials = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        var root = ProtocolDocumentCodec.Read(data, format);
        if (IsEnvelope(root))
        {
            if (credentials is null)
            {
                throw new InvalidDataException("Encrypted data requires credentials.");
            }

            var envelope = ProtocolDocumentValidator.Deserialize<DataEncryptionEnvelope>(root, format);
            var plaintext = Decrypt(envelope, format, credentials);
            try
            {
                return ImportPlaintext(format, ProtocolDocumentCodec.Read(plaintext, format));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }

        if (credentials is not null)
        {
            throw new InvalidDataException("Credentials were supplied for plaintext data.");
        }

        return ImportPlaintext(format, root);
    }

    public static bool IsEncrypted(byte[] data, DataFormat format)
    {
        ArgumentNullException.ThrowIfNull(data);
        return IsEnvelope(ProtocolDocumentCodec.Read(data, format));
    }

    public static GeneralVersion ReadVersion(byte[] data, DataFormat format, DataEncryptionCredentials? credentials = null)
    {
        return Import(data, format, credentials).GeneralVersion;
    }

    private static DataSnapshot ImportPlaintext(DataFormat format, JToken root)
    {
        if (IsEnvelope(root))
        {
            throw new InvalidDataException("The decrypted document is still encrypted.");
        }

        var snapshot = ProtocolDocumentValidator.Deserialize<DataSnapshot>(root, format);
        DataSnapshotValidator.Validate(snapshot);
        return snapshot;
    }

    private static byte[] Decrypt(DataEncryptionEnvelope envelope, DataFormat format, DataEncryptionCredentials credentials)
    {
        if (envelope.EnvelopeVersion != EnvelopeVersion.Current)
        {
            throw new InvalidDataException("Unsupported envelope version.");
        }

        if (envelope.Salt.Length != SaltLength || envelope.Ciphertext.Length < LayeredEncryption.Overhead)
        {
            throw new InvalidDataException("The encrypted envelope has invalid binary members.");
        }

        var expectedMethod = credentials.IsPassword ? PasswordDerivation : KeyDerivation;
        if (envelope.KeyDerivation != expectedMethod)
        {
            throw new InvalidDataException("The supplied credentials do not match the envelope key derivation method.");
        }

        var key = DeriveKey(credentials, envelope.KeyDerivation, envelope.Salt);
        try
        {
            return LayeredEncryption.Decrypt(key, envelope.Ciphertext,
                BuildAssociatedData(format, envelope.EnvelopeVersion, envelope.KeyDerivation, envelope.Salt));
        }
        catch (CryptographicException error)
        {
            throw new InvalidDataException("The encrypted data could not be authenticated.", error);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] DeriveKey(DataEncryptionCredentials credentials, string method, byte[] salt)
    {
        if (method == PasswordDerivation)
        {
            var password = credentials.GetPasswordBytes();
            try
            {
                return PasswordKeyDerivation.DeriveKey(password, salt, LayeredEncryption.KeyLength);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(password);
            }
        }

        if (method == KeyDerivation)
        {
            var keyMaterial = credentials.GetKeyMaterial();
            try
            {
                return EntropyKeyDerivation.DeriveKey(keyMaterial, LayeredEncryption.KeyLength, salt,
                    Encoding.ASCII.GetBytes(HkdfInfo));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keyMaterial);
            }
        }

        throw new InvalidDataException("Unsupported key derivation method.");
    }

    private static byte[] BuildAssociatedData(DataFormat format, EnvelopeVersion version, string method, byte[] salt)
    {
        var formatToken = format switch
        {
            DataFormat.Json => "Json",
            DataFormat.Yaml => "Yaml",
            DataFormat.Bson => "Bson",
            DataFormat.MessagePack => "MessagePack",
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
        return [.. Encoding.ASCII.GetBytes(AadPrefix), .. Encoding.ASCII.GetBytes(formatToken), (byte)'\n',
            .. Encoding.ASCII.GetBytes(version.ToString()), (byte)'\n', .. Encoding.ASCII.GetBytes(method), (byte)'\n', .. salt];
    }

    private static bool IsEnvelope(JToken root)
    {
        if (root is not JObject obj)
        {
            throw new InvalidDataException("The document root must be an object.");
        }

        var envelopeNames = new[] { "EnvelopeVersion", "KeyDerivation", "Salt", "Ciphertext" };
        var snapshotNames = new[] { "GeneralVersion", "Profiles", "Medications" };
        var envelopeMember = obj.Properties().Any(value => envelopeNames.Contains(value.Name, StringComparer.Ordinal));
        var snapshotMember = obj.Properties().Any(value => snapshotNames.Contains(value.Name, StringComparer.Ordinal));
        if (envelopeMember == snapshotMember)
        {
            throw new InvalidDataException("The document root must be exactly one snapshot or encrypted envelope.");
        }

        return envelopeMember;
    }
}
