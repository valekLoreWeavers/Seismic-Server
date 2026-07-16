using System.Collections.Generic;

/// <summary>
/// Turns the raw catalog into <see cref="SeismicGridData"/> by delegating the heavy bucketing to the
/// repository's SQL aggregation, then assembling dense per-cell time series. Synchronous (pure over
/// the DB) — callers offload it onto a worker thread.
/// </summary>
public class SeismicAggregator
{
    private const long MILLISECONDS_PER_DAY = 86400000L;

    private readonly IEarthquakeRepository _repository;

    public SeismicAggregator(IEarthquakeRepository repository)
    {
        _repository = repository;
    }

    public SeismicGridData Build(SeismicGridConfig config)
    {
        long binMs = config.BinDurationDays * MILLISECONDS_PER_DAY;

        IReadOnlyList<CellBinAggregate> aggregates = _repository.AggregateCellBins(
            config.CellSizeDegrees, binMs, 0L, config.AnalysisMinMagnitude);

        int binCount = 0;
        for (int i = 0; i < aggregates.Count; i++)
        {
            int bin = aggregates[i].BinIndex;
            if (bin + 1 > binCount)
            {
                binCount = bin + 1;
            }
        }

        Dictionary<GridCellKey, CellTimeSeries> cells = new Dictionary<GridCellKey, CellTimeSeries>();
        for (int i = 0; i < aggregates.Count; i++)
        {
            CellBinAggregate aggregate = aggregates[i];
            if (aggregate.BinIndex < 0 || aggregate.BinIndex >= binCount)
            {
                continue;
            }

            GridCellKey key = new GridCellKey(aggregate.ClatIndex, aggregate.ClonIndex);
            if (!cells.TryGetValue(key, out CellTimeSeries series))
            {
                series = new CellTimeSeries(key, binCount);
                cells[key] = series;
            }

            series.Counts[aggregate.BinIndex] = aggregate.EventCount;
            series.MaxMagnitudes[aggregate.BinIndex] = aggregate.MaxMagnitude;
            series.TotalCount += aggregate.EventCount;
        }

        return new SeismicGridData(config.CellSizeDegrees, binMs, binCount, cells);
    }
}
