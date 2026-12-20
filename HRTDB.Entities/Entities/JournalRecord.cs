namespace HRTDB.Entities.Entities;

/// <summary>EF Core entity mirroring <see cref="Domain.Models.JournalRecord"/>.</summary>
public class JournalRecord : HRTDB.Domain.Models.TrackedRecord
{
    public DateOnly Date { get; set; }
    public TimeOnly? Time { get; set; }

    public double? MoodScore { get; set; }

    public string? Title { get; set; }
    public string? Content { get; set; }
}
