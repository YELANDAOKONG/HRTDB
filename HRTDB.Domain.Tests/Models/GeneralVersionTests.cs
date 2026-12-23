using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class GeneralVersionTests
{
    [Fact]
    public void Increment_VersionComponent_ResetsLowerComponentsAndPreservesMetadata()
    {
        var original = new GeneralVersion
        {
            Major = 1, Minor = 2, Patch = 3, Revision = 4,
            Type = VersionType.Preview, Tag = "test", Hash = "local", Build = "sample", Comment = "Fixture",
        };

        AssertIncrement(original.IncrementMajor(), (2, 0, 0, 0), original);
        AssertIncrement(original.IncrementMinor(), (1, 3, 0, 0), original);
        AssertIncrement(original.IncrementPatch(), (1, 2, 4, 0), original);
        AssertIncrement(original.IncrementRevision(), (1, 2, 3, 5), original);
        Assert.Equal((1, 2, 3, 4), (original.Major, original.Minor, original.Patch, original.Revision));
    }

    [Fact]
    public void Increment_MaximumComponent_ThrowsRatherThanWrappingOrCarrying()
    {
        var maximum = new GeneralVersion { Major = int.MaxValue, Minor = int.MaxValue, Patch = int.MaxValue, Revision = int.MaxValue };

        Assert.Throws<OverflowException>(() => maximum.IncrementMajor());
        Assert.Throws<OverflowException>(() => maximum.IncrementMinor());
        Assert.Throws<OverflowException>(() => maximum.IncrementPatch());
        Assert.Throws<OverflowException>(() => maximum.IncrementRevision());
    }

    [Fact]
    public void NumericComponents_NegativeInitialization_RejectsEachComponent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(nameof(GeneralVersion.Major), () => new GeneralVersion { Major = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(nameof(GeneralVersion.Minor), () => new GeneralVersion { Minor = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(nameof(GeneralVersion.Patch), () => new GeneralVersion { Patch = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(nameof(GeneralVersion.Revision), () => new GeneralVersion { Revision = -1 });
    }

    [Fact]
    public void CompareTo_DifferentVersions_UsesLexicographicNumericPrecedence()
    {
        var version = new GeneralVersion { Major = 1, Minor = 2, Patch = 3, Revision = 4 };

        Assert.True(version > new GeneralVersion { Major = 0, Minor = int.MaxValue });
        Assert.True(version > new GeneralVersion { Major = 1, Minor = 1, Patch = int.MaxValue });
        Assert.True(version > new GeneralVersion { Major = 1, Minor = 2, Patch = 2, Revision = int.MaxValue });
        Assert.True(version < version.IncrementRevision());
        Assert.True(version.CompareTo(null) > 0);
    }

    [Fact]
    public void Equals_MatchingNumericComponents_IgnoresMetadataAndSharesHashCode()
    {
        var release = new GeneralVersion { Major = 1, Type = VersionType.Release, Tag = "release" };
        var preview = release with { Type = VersionType.Preview, Tag = "preview", Hash = "other" };

        Assert.Equal(release, preview);
        Assert.Equal(release.GetHashCode(), preview.GetHashCode());
        Assert.Equal(0, release.CompareTo(preview));
        Assert.True(release >= preview);
        Assert.True(release <= preview);
        Assert.NotEqual(release, preview.IncrementRevision());
    }

    private static void AssertIncrement(GeneralVersion actual, (int Major, int Minor, int Patch, int Revision) expected,
        GeneralVersion original)
    {
        Assert.Equal(expected, (actual.Major, actual.Minor, actual.Patch, actual.Revision));
        Assert.Equal(original.Type, actual.Type);
        Assert.Equal(original.Tag, actual.Tag);
        Assert.Equal(original.Hash, actual.Hash);
        Assert.Equal(original.Build, actual.Build);
        Assert.Equal(original.Comment, actual.Comment);
    }
}
