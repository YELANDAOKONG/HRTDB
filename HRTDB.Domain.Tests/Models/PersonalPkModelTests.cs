using HRTDB.Domain.Models;

namespace HRTDB.Domain.Tests.Models;

public sealed class PersonalPkModelTests
{
    public static TheoryData<decimal, decimal, decimal> Observations => new()
    {
        { 5.125m, 4.875m, 0.25m },
        { 4.875m, 5.125m, -0.25m },
        { 5.125m, 5.125m, 0m },
        { 0m, 0.001m, -0.001m },
    };

    [Theory]
    [MemberData(nameof(Observations))]
    public void Residual_ObservedAndPredictedValues_ReturnsSignedDifference(decimal observed, decimal predicted, decimal expected)
    {
        var observation = new PkObservation { Observed = observed, Predicted = predicted };

        Assert.Equal(expected, observation.Residual);
    }
}
