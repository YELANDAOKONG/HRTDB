using HRTDB.Domain.Enums;
using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class PkParameterTests
{
    [Fact]
    public void Vector_RequiresEachCoordinateOnceInEachFrame()
    {
        var time = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.FromHours(8));
        var vector = new PkParameter { Name = "Sample", Shape = ParameterShape.Vector, Rows = 2 };
        vector.Values.Add(new() { Row = 1, At = time, Value = -2 });
        Assert.False(vector.IsValid());
        vector.Values.Add(new() { Row = 0, At = time.ToUniversalTime(), Value = 0 });
        Assert.True(vector.IsValid());
        Assert.Equal(TimeSpan.Zero, vector.Values[0].At!.Value.Offset);
        vector.Values.Add(new() { Row = 0, At = time });
        Assert.False(vector.IsValid());
        vector.Values[2] = new() { Row = 0 };
        vector.Values.Add(new() { Row = 1 });
        Assert.False(vector.IsValid());
    }

    [Fact]
    public void Scalar_RejectsInvalidCoordinatesOrDimensions()
    {
        var parameter = new PkParameter { Name = "Sample", Values = [new() { Value = 0 }] };
        Assert.True(parameter.IsValid());
        parameter.Values[0] = new() { Column = -1 };
        Assert.False(parameter.IsValid());
        parameter.Rows = int.MaxValue;
        parameter.Columns = int.MaxValue;
        parameter.Shape = ParameterShape.Matrix;
        parameter.Values[0] = new();
        Assert.False(parameter.IsValid());
    }
}
