using System;
using System.Collections.Generic;

/// <summary>
/// Retrospective validation of the Poisson/Gutenberg–Richter forecast. Fits each cell on the training
/// window (catalog start → split), forecasts P(≥1 M≥target) over the test window (split → now), then
/// checks the held-out data for whether such an event actually occurred. Produces calibration bins,
/// the Brier score, and the Brier skill score against the climatological base rate.
/// </summary>
public class BacktestService
{
    private const double MILLISECONDS_PER_YEAR = 365.25 * 86400000.0;
    private const int BIN_COUNT = 10;

    private readonly IEarthquakeRepository _repository;
    private readonly HazardAnalyzer _analyzer;
    private readonly DeclusteredCellAggregator _declusteredAggregator;

    public BacktestService(
        IEarthquakeRepository repository,
        HazardAnalyzer analyzer,
        DeclusteredCellAggregator declusteredAggregator)
    {
        _repository = repository;
        _analyzer = analyzer;
        _declusteredAggregator = declusteredAggregator;
    }

    public BacktestResult Run(SeismicGridConfig config, long splitUnixMs, long nowUnixMs, double targetMagnitude)
    {
        double cellSize = config.CellSizeDegrees;
        double completeness = config.CompletenessMagnitude;

        long earliest = EarliestMs();
        double trainYears = Math.Max((splitUnixMs - earliest) / MILLISECONDS_PER_YEAR, 0.01);
        double horizonYears = Math.Max((nowUnixMs - splitUnixMs) / MILLISECONDS_PER_YEAR, 0.01);

        IReadOnlyList<CellMagnitudeAggregate> train = config.EnableDeclustering
            ? _declusteredAggregator.Aggregate(cellSize, completeness, config.DeclusterWindowScale, earliest, splitUnixMs)
            : _repository.AggregateCellMagnitudesInRange(cellSize, completeness, earliest, splitUnixMs);
        IReadOnlyList<CellMagnitudeAggregate> testEvents =
            _repository.AggregateCellMagnitudesInRange(cellSize, targetMagnitude, splitUnixMs, nowUnixMs);

        HashSet<GridCellKey> occurred = new HashSet<GridCellKey>();
        for (int i = 0; i < testEvents.Count; i++)
        {
            occurred.Add(new GridCellKey(testEvents[i].ClatIndex, testEvents[i].ClonIndex));
        }

        double[] predictedSum = new double[BIN_COUNT];
        double[] observedSum = new double[BIN_COUNT];
        int[] binCount = new int[BIN_COUNT];

        List<CellOutcome> outcomes = new List<CellOutcome>();
        double brierSum = 0.0;
        int tested = 0;
        int occurredCount = 0;

        for (int i = 0; i < train.Count; i++)
        {
            CellMagnitudeAggregate aggregate = train[i];
            CellHazard hazard = _analyzer.Estimate(
                aggregate.EventCount, aggregate.SumMagnitude, trainYears, completeness, targetMagnitude, horizonYears,
                config.MinReliableEvents, config.BValueMin, config.BValueMax);

            if (hazard.IsValid)
            {
                GridCellKey key = new GridCellKey(aggregate.ClatIndex, aggregate.ClonIndex);
                double p = Clamp01(hazard.Probability);
                bool happened = occurred.Contains(key);
                double y = happened ? 1.0 : 0.0;

                brierSum += (p - y) * (p - y);
                tested++;
                if (happened)
                {
                    occurredCount++;
                }

                int bin = Math.Min((int)(p * BIN_COUNT), BIN_COUNT - 1);
                predictedSum[bin] += p;
                observedSum[bin] += y;
                binCount[bin]++;

                outcomes.Add(new CellOutcome(key, p, happened));
            }
        }

        double brier = tested > 0 ? brierSum / tested : 0.0;
        double baseRate = tested > 0 ? (double)occurredCount / tested : 0.0;
        double brierReference = baseRate * (1.0 - baseRate);
        double skill = brierReference > 0.0 ? 1.0 - brier / brierReference : 0.0;

        List<ReliabilityBin> bins = new List<ReliabilityBin>();
        for (int b = 0; b < BIN_COUNT; b++)
        {
            if (binCount[b] > 0)
            {
                bins.Add(new ReliabilityBin(predictedSum[b] / binCount[b], observedSum[b] / binCount[b], binCount[b]));
            }
        }

        return new BacktestResult(bins.ToArray(), brier, skill, tested, baseRate, outcomes);
    }

    private long EarliestMs()
    {
        long? usgs = _repository.EarliestOriginTimeUnixMs(EarthquakeSourceNames.USGS);
        long? emsc = _repository.EarliestOriginTimeUnixMs(EarthquakeSourceNames.EMSC);

        long earliest = 0;
        if (usgs.HasValue && emsc.HasValue)
        {
            earliest = Math.Min(usgs.Value, emsc.Value);
        }
        else if (usgs.HasValue)
        {
            earliest = usgs.Value;
        }
        else if (emsc.HasValue)
        {
            earliest = emsc.Value;
        }
        return earliest;
    }

    private static double Clamp01(double value)
    {
        return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
    }
}
