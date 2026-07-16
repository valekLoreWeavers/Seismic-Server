/// <summary>
/// Probabilistic hazard estimate for one cell: the Gutenberg–Richter b-value, the Poisson annual
/// rate of the target magnitude, the probability of at least one such event within the horizon, and
/// the mean return period. <see cref="IsValid"/> is false when there is too little data to fit.
/// </summary>
public readonly struct CellHazard
{
    public readonly double BValue;
    public readonly double AnnualRateTarget;
    public readonly double Probability;
    public readonly double ReturnPeriodYears;
    public readonly bool IsValid;

    public CellHazard(double bValue, double annualRateTarget, double probability, double returnPeriodYears, bool isValid)
    {
        BValue = bValue;
        AnnualRateTarget = annualRateTarget;
        Probability = probability;
        ReturnPeriodYears = returnPeriodYears;
        IsValid = isValid;
    }
}
