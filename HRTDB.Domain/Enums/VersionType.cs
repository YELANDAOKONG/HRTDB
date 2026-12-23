namespace HRTDB.Domain.Enums;

/// <summary>Release channel for a general version.</summary>
public enum VersionType
{
    Unknown = 0,
    Release,
    Canary,
    Nightly,
    Dev,
    Debug
}
