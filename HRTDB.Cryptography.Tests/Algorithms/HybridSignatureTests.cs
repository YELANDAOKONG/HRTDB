using HRTDB.Cryptography.Algorithms;
using HRTDB.Cryptography.Keys.Signatures;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class HybridSignatureTests
{
    [Fact]
    public void SignAndVerify_ValidMessageAndDomain()
    {
        var generator = new HybridSignatureKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits));
        var pair = generator.GenerateKeyPair();
        var message = "message"u8.ToArray();
        var signer = new HybridSignature("test-domain"u8);
        signer.Init(true, pair.Private);
        signer.BlockUpdate(message);
        var signature = signer.GenerateSignature();
        var signatureCopy = signature.ToArray();
        signatureCopy[^1] ^= 1;

        Assert.Equal(HybridSignature.SignatureLength, signature.Length);
        Assert.True(HybridSignature.Verify(
            ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey(), message, signature, "test-domain"u8));
        Assert.False(HybridSignature.Verify(
            ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey(), "changed"u8, signature, "test-domain"u8));
        Assert.False(HybridSignature.Verify(
            ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey(), message, signature, "different"u8));
        Assert.False(HybridSignature.Verify(
            ((HybridSignatureKeyParameters)pair.Public).ExportPublicKey(), message, signatureCopy, "test-domain"u8));
        Assert.False(HybridSignature.Verify(new byte[1], message, signature));
        Assert.False(HybridSignature.Verify(((HybridSignatureKeyParameters)pair.Public).ExportPublicKey(), message, signature.AsSpan(1)));
        var verifier = new HybridSignature("test-domain"u8);
        verifier.Init(false, pair.Public);
        verifier.BlockUpdate(message);
        Assert.False(verifier.VerifySignature(signatureCopy));
        verifier.BlockUpdate(message);
        Assert.True(verifier.VerifySignature(signature));
    }

    [Fact]
    public void Signer_RejectsWrongKeyAndInvalidOperationOrder()
    {
        var generator = new HybridSignatureKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridSignatureKeyGenerator.RsaBits));
        var pair = generator.GenerateKeyPair();
        var uninitialized = new HybridSignature();

        Assert.Throws<InvalidOperationException>(() => uninitialized.BlockUpdate("data"u8));
        Assert.Throws<InvalidOperationException>(uninitialized.GenerateSignature);
        Assert.Throws<ArgumentException>(() => uninitialized.Init(true, pair.Public));
        uninitialized.Init(false, pair.Public);
        Assert.Throws<InvalidOperationException>(uninitialized.GenerateSignature);
        Assert.False(uninitialized.VerifySignature([]));
        uninitialized.Init(true, pair.Private);
        Assert.Throws<InvalidOperationException>(() => uninitialized.VerifySignature([]));
    }
}
