using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>
/// A four-part version whose ordering and equality depend only on its numeric components.
/// Increment methods return a new version, preserving metadata and resetting less significant components.
/// </summary>
public sealed record GeneralVersion : IComparable<GeneralVersion>
{
    private const int MaxTagLength = 64;
    private const int MaxHashLength = 256;
    private const int MaxBuildLength = 128;
    private const int MaxCommentLength = 1024;

    /// <summary>Breaking API, architecture, or data changes.</summary>
    public int Major
    {
        get;
        init => field = ValidateComponent(value, nameof(Major));
    }

    /// <summary>Backward-compatible features or public interfaces.</summary>
    public int Minor
    {
        get;
        init => field = ValidateComponent(value, nameof(Minor));
    }

    /// <summary>Backward-compatible fixes or improvements.</summary>
    public int Patch
    {
        get;
        init => field = ValidateComponent(value, nameof(Patch));
    }

    /// <summary>Builds or small adjustments that leave public APIs and core behavior unchanged.</summary>
    public int Revision
    {
        get;
        init => field = ValidateComponent(value, nameof(Revision));
    }

    public VersionType Type { get; init; } = VersionType.Unknown;

    public string? Tag
    {
        get;
        init => field = ValidateLength(value, MaxTagLength, nameof(Tag));
    }

    public string? Hash
    {
        get;
        init => field = ValidateLength(value, MaxHashLength, nameof(Hash));
    }

    public string? Build
    {
        get;
        init => field = ValidateLength(value, MaxBuildLength, nameof(Build));
    }

    public string? Comment
    {
        get;
        init => field = ValidateLength(value, MaxCommentLength, nameof(Comment));
    }

    private (int Major, int Minor, int Patch, int Revision) Components => (Major, Minor, Patch, Revision);

    public GeneralVersion IncrementMajor() => this with { Major = checked(Major + 1), Minor = 0, Patch = 0, Revision = 0 };

    public GeneralVersion IncrementMinor() => this with { Minor = checked(Minor + 1), Patch = 0, Revision = 0 };

    public GeneralVersion IncrementPatch() => this with { Patch = checked(Patch + 1), Revision = 0 };

    public GeneralVersion IncrementRevision() => this with { Revision = checked(Revision + 1) };

    public int CompareTo(GeneralVersion? other) => other is null ? 1 : Components.CompareTo(other.Components);

    public bool Equals(GeneralVersion? other) => other is not null && Components == other.Components;

    public override int GetHashCode() => Components.GetHashCode();

    public static bool operator <(GeneralVersion? left, GeneralVersion? right) => Comparer<GeneralVersion>.Default.Compare(left, right) < 0;

    public static bool operator <=(GeneralVersion? left, GeneralVersion? right) => Comparer<GeneralVersion>.Default.Compare(left, right) <= 0;

    public static bool operator >(GeneralVersion? left, GeneralVersion? right) => Comparer<GeneralVersion>.Default.Compare(left, right) > 0;

    public static bool operator >=(GeneralVersion? left, GeneralVersion? right) => Comparer<GeneralVersion>.Default.Compare(left, right) >= 0;

    private static int ValidateComponent(int value, string parameterName)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, parameterName);
        return value;
    }

    private static string? ValidateLength(string? value, int maxLength, string parameterName)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value?.Length ?? 0, maxLength, parameterName);
        return value;
    }
}
