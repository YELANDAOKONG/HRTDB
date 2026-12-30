using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;

using HRTDB.Cryptography.Algorithms;
using HRTDB.Cryptography.Keys.Exchanges;
using HRTDB.Cryptography.Keys.Signatures;

namespace HRTDB.Cryptography.Web;

[SupportedOSPlatform("browser")]
public static partial class CryptographyExports
{
    [JSExport]
    public static byte[] GenerateSalt() => PasswordKeyDerivation.GenerateSalt();

    [JSExport]
    public static byte[] DerivePasswordKey(byte[] password, byte[] salt, int outputLength)
    {
        try
        {
            return PasswordKeyDerivation.DeriveKey(password, salt, outputLength);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }

    [JSExport]
    public static byte[] DeriveEntropyKey(byte[] material, int outputLength, byte[] salt, byte[] info)
    {
        try
        {
            return EntropyKeyDerivation.DeriveKey(material, outputLength, salt, info);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(material);
        }
    }

    [JSExport]
    public static byte[] GenerateLayeredKey() => LayeredEncryption.GenerateKey();

    [JSExport]
    public static byte[] Encrypt(byte[] key, byte[] plaintext, byte[] associatedData) =>
        LayeredEncryption.Encrypt(key, plaintext, associatedData);

    [JSExport]
    public static byte[] Decrypt(byte[] key, byte[] ciphertext, byte[] associatedData) =>
        LayeredEncryption.Decrypt(key, ciphertext, associatedData);

    [JSExport]
    public static byte[] GenerateStorageKey() => StorageEncryption.GenerateKey();

    [JSExport]
    public static byte[] EncryptStorage(byte[] key, byte[] tweak, byte[] plaintext) =>
        StorageEncryption.Encrypt(key, tweak, plaintext);

    [JSExport]
    public static byte[] DecryptStorage(byte[] key, byte[] tweak, byte[] ciphertext) =>
        StorageEncryption.Decrypt(key, tweak, ciphertext);

    [JSExport]
    [return: JSMarshalAs<JSType.Any>]
    public static object GenerateSignatureKeyPair() => new HybridSignatureKeyGenerator().GenerateKeyPair();

    [JSExport]
    [return: JSMarshalAs<JSType.Any>]
    public static object GenerateExchangeKeyPair() => new HybridExchangeKeyGenerator().GenerateKeyPair();

    [JSExport]
    public static byte[] ExportPublicKey([JSMarshalAs<JSType.Any>] object pair) =>
        ((AsymmetricCipherKeyPair)pair).Public switch
        {
            HybridSignatureKeyParameters signature => signature.ExportPublicKey(),
            HybridExchangeKeyParameters exchange => exchange.ExportPublicKey(),
            _ => throw new ArgumentException("Unsupported key pair.", nameof(pair))
        };

    [JSExport]
    public static byte[] Sign([JSMarshalAs<JSType.Any>] object pair, byte[] message, byte[] domain)
    {
        var signer = new HybridSignature(domain);
        signer.Init(true, ((AsymmetricCipherKeyPair)pair).Private);
        signer.BlockUpdate(message);
        return signer.GenerateSignature();
    }

    [JSExport]
    public static bool Verify(byte[] publicKey, byte[] message, byte[] signature, byte[] domain) =>
        HybridSignature.Verify(publicKey, message, signature, domain);

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Any>>]
    public static object[] Encapsulate(byte[] publicKey, byte[] domain)
    {
        IKemEncapsulator exchange = new HybridExchange(domain);
        exchange.Init(HybridExchangeKeyParameters.FromPublicKey(publicKey));
        var encapsulation = new byte[HybridExchange.EncapsulationLength];
        var secret = new byte[HybridExchange.SharedKeyLength];
        exchange.Encapsulate(encapsulation, secret);
        return [encapsulation, secret];
    }

    [JSExport]
    public static byte[] Decapsulate([JSMarshalAs<JSType.Any>] object pair, byte[] encapsulation, byte[] domain)
    {
        IKemDecapsulator exchange = new HybridExchange(domain);
        exchange.Init(((AsymmetricCipherKeyPair)pair).Private);
        var secret = new byte[HybridExchange.SharedKeyLength];
        exchange.Decapsulate(encapsulation, secret);
        return secret;
    }
}
