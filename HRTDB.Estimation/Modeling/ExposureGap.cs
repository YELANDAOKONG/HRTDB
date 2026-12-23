namespace HRTDB.Estimation.Modeling;

internal readonly record struct ExposureGap(DateOnly Date, TimeOnly? Time)
{
    public bool Affects(DateTimeOffset at)
    {
        var utc = at.UtcDateTime;
        var date = DateOnly.FromDateTime(utc);
        return date > Date || date == Date && (Time is null || TimeOnly.FromDateTime(utc) >= Time.Value);
    }
}
