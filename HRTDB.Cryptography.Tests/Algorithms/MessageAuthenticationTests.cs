using System.Security.Cryptography;

using HRTDB.Cryptography.Algorithms;

namespace HRTDB.Cryptography.Tests.Algorithms;

public sealed class MessageAuthenticationTests
{
    [Fact]
    public void ComputeTag_MatchesRfc4231CaseOne()
    {
        var key = Enumerable.Repeat((byte)0x0b, 20).ToArray();
        var expected = Convert.FromHexString(
            "87aa7cdea5ef619d4ff0b4241a1d6cb02379f4e2ce4ec2787ad0b30545e17cde" +
            "daa833b7d6b8a702038b274eaea3f4e4be9d914eeb61f1702e696c203a126854");

        Assert.Equal(expected, MessageAuthentication.ComputeTag(key, "Hi There"u8));
        Assert.True(MessageAuthentication.Verify(key, "Hi There"u8, expected));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(131)]
    public void ComputeTag_EmptyMessageMatchesDotNetAndPreservesTrailingBytes(int keyLength)
    {
        var key = new byte[keyLength];
        Span<byte> output = stackalloc byte[MessageAuthentication.TagLength + 1];
        output[^1] = 42;

        MessageAuthentication.ComputeTag(key, [], output);

        Assert.Equal(HMACSHA512.HashData(key, Array.Empty<byte>()), output[..^1].ToArray());
        Assert.Equal(42, output[^1]);
    }

    [Fact]
    public void ComputeTag_RejectsShortOutput()
    {
        var output = new byte[MessageAuthentication.TagLength - 1];
        Assert.Throws<ArgumentException>("output", () => MessageAuthentication.ComputeTag("key"u8, [], output));
    }

    [Fact]
    public void Verify_RejectsMismatchedInputsAndInvalidLengths()
    {
        var tag = MessageAuthentication.ComputeTag("key"u8, "message"u8);
        Assert.False(MessageAuthentication.Verify("other"u8, "message"u8, tag));
        Assert.False(MessageAuthentication.Verify("key"u8, "changed"u8, tag));
        Assert.False(MessageAuthentication.Verify("key"u8, "message"u8, tag.AsSpan(1)));
        Assert.False(MessageAuthentication.Verify("key"u8, "message"u8, [.. tag, 0]));
        tag[^1] ^= 1;
        Assert.False(MessageAuthentication.Verify("key"u8, "message"u8, tag));
    }
}
