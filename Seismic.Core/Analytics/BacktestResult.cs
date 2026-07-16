using System.Collections.Generic;

/// <summary>One reliability-diagram bin: mean forecast probability vs the observed frequency of events.</summary>
public readonly struct ReliabilityBin
{
    public readonly double MeanPredicted;
    public readonly double ObservedFrequency;
    public readonly int Count;

    public ReliabilityBin(double meanPredicted, double observedFrequency, int count)
    {
        MeanPredicted = meanPredicted;
        ObservedFrequency = observedFrequency;
        Count = count;
    }
}

/// <summary>Per-cell backtest outcome: forecast probability (from train) and whether it actually happened in test.</summary>
public readonly struct CellOutcome
{
    public readonly GridCellKey Key;
    public readonly double Predicted;
    public readonly bool Occurred;

    public CellOutcome(GridCellKey key, double predicted, bool occurred)
    {
        Key = key;
        Predicted = predicted;
        Occurred = occurred;
    }
}

/// <summary>
/// Result of a retrospective forecast test: calibration bins, the Brier score and Brier skill score
/// (vs the climatological base rate), and per-cell outcomes for the hit/miss map.
/// </summary>
public class BacktestResult
{
    public ReliabilityBin[] Bins { get; }
    public double BrierScore { get; }
    public double BrierSkillScore { get; }
    public int CellsTested { get; }
    public double BaseRate { get; }
    public IReadOnlyList<CellOutcome> Outcomes { get; }

    public BacktestResult(
        ReliabilityBin[] bins,
        double brierScore,
        double brierSkillScore,
        int cellsTested,
        double baseRate,
        IReadOnlyList<CellOutcome> outcomes)
    {
        Bins = bins;
        BrierScore = brierScore;
        BrierSkillScore = brierSkillScore;
        CellsTested = cellsTested;
        BaseRate = baseRate;
        Outcomes = outcomes;
    }
}
