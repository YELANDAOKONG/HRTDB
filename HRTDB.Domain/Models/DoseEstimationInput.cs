namespace HRTDB.Domain.Models;

/// <summary>One algorithm-specific scalar, independent of observed administration facts.</summary>
public sealed record DoseEstimationInput(string AlgorithmId, string Name, decimal Value, string? Unit = null)
{
    public bool IsValid() => !string.IsNullOrWhiteSpace(AlgorithmId) && AlgorithmId == AlgorithmId.Trim() &&
        !string.IsNullOrWhiteSpace(Name) && Name == Name.Trim() && (Unit == null || !string.IsNullOrWhiteSpace(Unit));
}
