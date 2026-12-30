namespace HRTDB.Estimation.Modeling;

// Sources: Oyama src/domain/shared/math.ts (stable divided differences) and Kira
// src/pk/kernels.ts (Bateman, sequential chain and finite delivery).
internal static class Kinetics
{
    internal static double Chain(double hours, double absorption, double hydrolysis, double elimination)
    {
        if (hours <= 0 || absorption <= 0)
        {
            return 0;
        }

        return hydrolysis == 0
            ? absorption * IntegratedExponential(absorption, elimination, hours)
            : absorption * hydrolysis * SecondDifference(absorption, hydrolysis, elimination, hours);
    }

    internal static double FiniteDelivery(double hours, double deliveryHours, double absorption, double elimination)
    {
        if (hours <= 0)
        {
            return 0;
        }

        var delivered = Math.Min(hours, deliveryHours);
        // Once delivery stops, only elimination of the amount already absorbed continues.
        var input = absorption == 0
            ? -double.ExpM1(-elimination * delivered) / elimination
            : Chain(delivered, absorption, 0, elimination);
        return input * Math.Exp(-elimination * (hours - delivered));
    }

    internal static double IntegratedExponential(double a, double b, double hours)
    {
        var difference = Math.Abs(a - b);
        var integral = difference == 0 ? hours : -double.ExpM1(-difference * hours) / difference;
        return Math.Exp(-Math.Min(a, b) * hours) * integral;
    }

    private static double SecondDifference(double a, double b, double c, double hours)
    {
        if (a > b) (a, b) = (b, a);
        if (b > c) (b, c) = (c, b);
        if (a > b) (a, b) = (b, a);
        if ((c - a) * hours >= .5)
        {
            return (IntegratedExponential(a, b, hours) - IntegratedExponential(b, c, hours)) / (c - a);
        }

        // Expand around the mean when subtracting the first differences would lose precision.
        var mean = (a + b + c) / 3;
        var u = (mean - a) * hours;
        var v = (mean - b) * hours;
        var w = (mean - c) * hours;
        double h1 = 1, h2 = 1, h3 = 1, factorial = 2, sum = .5;
        for (var j = 1; j < 20; j++)
        {
            h1 *= u;
            h2 = h1 + v * h2;
            h3 = h2 + w * h3;
            factorial *= j + 2;
            sum += h3 / factorial;
        }

        return hours * hours * Math.Exp(-mean * hours) * sum;
    }
}
