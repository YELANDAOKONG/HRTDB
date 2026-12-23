using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class HybridDomainTests
{
    [Fact]
    public void CreatePrefix_EncodesDomainLengthAndInputs()
    {
        byte[] suite = [1, 2];
        byte[] domain = [3, 4, 5];
        byte[] publicKey = [6, 7];

        var prefix = HybridDomain.CreatePrefix(suite, domain, publicKey);

        Assert.Equal(new byte[] { 1, 2, 0, 0, 0, 0, 3, 3, 4, 5, 6, 7 }, prefix);
        Assert.Equal(new byte[] { 1, 2, 0, 0, 0, 0, 0, 6, 7 }, HybridDomain.CreatePrefix(suite, [], publicKey));
    }
}
