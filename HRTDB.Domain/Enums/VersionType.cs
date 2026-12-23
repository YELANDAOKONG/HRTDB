namespace HRTDB.Domain.Enums;

/// <summary>Release channel for a general version.</summary>
/// <remarks>Channel values do not affect version precedence.</remarks>
public enum VersionType
{
    Unknown = 0,

    Release,
    Stable,

    Preview,
    Beta,
    Alpha,
    Canary,
    Nightly,

    Dev,
    Debug,
    Local
}
