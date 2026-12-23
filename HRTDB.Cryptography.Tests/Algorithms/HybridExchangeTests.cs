using HRTDB.Cryptography.Algorithms;
using HRTDB.Cryptography.Keys.Exchanges;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class HybridExchangeTests
{
    [Fact]
    public void EncapsulateAndDecapsulate_ProduceSameSharedKey()
    {
        var generator = new HybridExchangeKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridExchangeKeyGenerator.DhBits));
        var pair = generator.GenerateKeyPair();
        var encapsulator = new HybridExchange();
        ((IKemEncapsulator)encapsulator).Init(pair.Public);
        var decapsulator = new HybridExchange();
        ((IKemDecapsulator)decapsulator).Init(pair.Private);
        var packetBuffer = new byte[HybridExchange.EncapsulationLength + 2];
        var senderKeyBuffer = new byte[HybridExchange.SharedKeyLength + 3];
        var receiverKeyBuffer = new byte[HybridExchange.SharedKeyLength + 4];

        encapsulator.Encapsulate(packetBuffer, 1, HybridExchange.EncapsulationLength,
            senderKeyBuffer, 2, HybridExchange.SharedKeyLength);
        decapsulator.Decapsulate(packetBuffer, 1, HybridExchange.EncapsulationLength,
            receiverKeyBuffer, 3, HybridExchange.SharedKeyLength);

        Assert.Equal(senderKeyBuffer.AsSpan(2, HybridExchange.SharedKeyLength).ToArray(),
            receiverKeyBuffer.AsSpan(3, HybridExchange.SharedKeyLength).ToArray());
        Assert.Throws<InvalidOperationException>(() => decapsulator.Decapsulate(
            packetBuffer.AsSpan(1, HybridExchange.EncapsulationLength),
            receiverKeyBuffer.AsSpan(3, HybridExchange.SharedKeyLength)));
    }

    [Fact]
    public void EncapsulateAndDecapsulate_RejectInvalidStateBuffersAndMismatchedDomain()
    {
        var generator = new HybridExchangeKeyGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), HybridExchangeKeyGenerator.DhBits));
        var pair = generator.GenerateKeyPair();
        var publicKey = pair.Public;
        var privateKey = pair.Private;
        var encapsulator = new HybridExchange();
        var decapsulator = new HybridExchange();
        Assert.Throws<InvalidOperationException>(() => encapsulator.Encapsulate(
            new byte[HybridExchange.EncapsulationLength], new byte[HybridExchange.SharedKeyLength]));
        Assert.Throws<InvalidOperationException>(() => decapsulator.Decapsulate(
            new byte[HybridExchange.EncapsulationLength], new byte[HybridExchange.SharedKeyLength]));
        Assert.Throws<ArgumentException>(() => ((IKemEncapsulator)encapsulator).Init(privateKey));
        Assert.Throws<ArgumentException>(() => ((IKemDecapsulator)decapsulator).Init(publicKey));
        ((IKemEncapsulator)encapsulator).Init(publicKey);

        Assert.Throws<ArgumentException>(() => encapsulator.Encapsulate(
            new byte[HybridExchange.EncapsulationLength - 1], new byte[HybridExchange.SharedKeyLength]));
        Assert.Throws<ArgumentException>(() => encapsulator.Encapsulate(
            new byte[HybridExchange.EncapsulationLength], new byte[HybridExchange.SharedKeyLength - 1]));
        ((IKemDecapsulator)decapsulator).Init(privateKey);
        Assert.Throws<ArgumentException>(() => decapsulator.Decapsulate(
            new byte[HybridExchange.EncapsulationLength - 1], new byte[HybridExchange.SharedKeyLength]));
        Assert.Throws<ArgumentException>(() => decapsulator.Decapsulate(
            new byte[HybridExchange.EncapsulationLength], new byte[HybridExchange.SharedKeyLength - 1]));
        var overlapping = new byte[HybridExchange.EncapsulationLength];
        Assert.Throws<ArgumentException>(() => encapsulator.Encapsulate(
            overlapping.AsSpan(), overlapping.AsSpan(0, HybridExchange.SharedKeyLength)));

        var packet = new byte[HybridExchange.EncapsulationLength];
        var senderKey = new byte[HybridExchange.SharedKeyLength];
        var receiverKey = new byte[HybridExchange.SharedKeyLength];
        encapsulator.Encapsulate(packet, senderKey);
        var wrongDomainDecapsulator = new HybridExchange("wrong-domain"u8);
        ((IKemDecapsulator)wrongDomainDecapsulator).Init(privateKey);
        wrongDomainDecapsulator.Decapsulate(packet, receiverKey);

        Assert.NotEqual(senderKey, receiverKey);
    }
}
