using System;

/// <summary>
/// Estimates seismic hazard for a cell by combining the Gutenberg–Richter frequency–magnitude law
/// with a Poisson occurrence model:
///   b-value (Aki 1965 MLE) = log10(e) / (meanMag − Mc + ΔM/2)
///   λ(≥Mt) = rate(≥Mc) · 10^(−b·(Mt − Mc))          (extrapolated annual rate of the target)
///   P(≥1 in H yr) = 1 − e^(−λ·H)                     (Poisson)
/// Cells below <paramref name="minEvents"/> are rejected (unstable fit), and the b-value is clamped to
/// a plausible tectonic range so finite-sample noise can't over-project the extrapolation to the target.
/// </summary>
public class HazardAnalyzer
{
    private const double MAGNITUDE_BIN = 0.1;

    private static readonly double LOG10_E = Math.Log10(Math.E);

    public CellHazard Estimate(
        int eventCount,
        double sumMagnitude,
        double catalogYears,
        double completenessMagnitude,
        double targetMagnitude,
        double horizonYears,
        int minEvents,
        double bValueMin,
        double bValueMax)
    {
        CellHazard result = new CellHazard(0.0, 0.0, 0.0, double.PositiveInfinity, false);

        if (eventCount >= minEvents && catalogYears > 0.0)
        {
            double meanMagnitude = sumMagnitude / eventCount;
            double denominator = meanMagnitude - completenessMagnitude + MAGNITUDE_BIN * 0.5;

            if (denominator > 0.0)
            {
                double bValue = Math.Min(bValueMax, Math.Max(bValueMin, LOG10_E / denominator));
                double rateAtCompleteness = eventCount / catalogYears;
                double lambda = rateAtCompleteness * Math.Pow(10.0, -bValue * (targetMagnitude - completenessMagnitude));
                double probability = 1.0 - Math.Exp(-lambda * horizonYears);
                double returnPeriod = lambda > 0.0 ? 1.0 / lambda : double.PositiveInfinity;

                result = new CellHazard(bValue, lambda, probability, returnPeriod, true);
            }
        }

        return result;
    }
}
