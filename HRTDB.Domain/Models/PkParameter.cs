using HRTDB.Domain.Enums;

namespace HRTDB.Domain.Models;

/// <summary>Each timestamp identifies a complete frame of the same shape. Timeless values use one null frame.</summary>
public sealed class PkParameter : TrackedRecord
{
    public Guid ModelId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Unit { get; set; }
    public ParameterShape Shape { get; set; }
    public int Rows { get; set; } = 1;
    public int Columns { get; set; } = 1;
    public List<PkParameterValue> Values { get; set; } = [];

    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim() != Name || (Unit != null && string.IsNullOrWhiteSpace(Unit)) ||
            Rows < 1 || Columns < 1 || !Enum.IsDefined(Shape) || Values.Count == 0 ||
            (Shape == ParameterShape.Scalar && Rows != 1) || (Shape != ParameterShape.Matrix && Columns != 1))
        {
            return false;
        }

        var cells = new HashSet<(DateTimeOffset?, int, int)>();
        foreach (var cell in Values)
        {
            if (cell is null || cell.Row < 0 || cell.Row >= Rows || cell.Column < 0 || cell.Column >= Columns ||
                cell.At.HasValue != Values[0].At.HasValue || !cells.Add((cell.At, cell.Row, cell.Column)))
            {
                return false;
            }
        }

        return Values.GroupBy(cell => cell.At).All(frame => frame.Count() == (long)Rows * Columns);
    }
}
