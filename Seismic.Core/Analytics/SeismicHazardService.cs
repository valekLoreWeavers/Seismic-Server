using System.Collections.Generic;

/// <summary>
/// Computes the Poisson/Gutenberg–Richter hazard for every active cell — the data behind the hazard
/// map and the region panel. Synchronous over the DB; callers offload it onto a worker thread.
/// </summary>
public class SeismicHazardService
{
    private const double MILLISECONDS_PER_YEAR = 365.25 * 86400000.0;

    private readonly IEarthquakeRepository _repository;
    private readonly HazardAnalyzer _analyzer;
    private readonly DeclusteredCellAggregator _declusteredAggregator;

    public SeismicHazardService(
        IEarthquakeRepository repository,
        HazardAnalyzer analyzer,
        DeclusteredCellAggregator declusteredAggregator)
    {
        _repository = repository;
        _analyzer = analyzer;
        _declusteredAggregator = declusteredAggregator;
    }

    public IReadOnlyList<CellHazardResult> ComputeAll(SeismicGridConfig config, double target, double horizon)
    {
        double cellSize = config.CellSizeDegrees;
        double completeness = config.CompletenessMagnitude;
        double catalogYears = ComputeCatalogYears();

        IReadOnlyList<CellMagnitudeAggregate> aggregates = config.EnableDeclustering
            ? _declusteredAggregator.Aggregate(cellSize, completeness, config.DeclusterWindowScale, null, null)
            : _repository.AggregateCellMagnitudes(cellSize, completeness);
        SeismicGrid grid = new SeismicGrid(cellSize);

        List<CellHazardResult> results = new List<CellHazardResult>(aggregates.Count);
        for (int i = 0; i < aggregates.Count; i++)
        {
            CellMagnitudeAggregate aggregate = aggregates[i];
            GridCellKey key = new GridCellKey(aggregate.ClatIndex, aggregate.ClonIndex);
            CellHazard hazard = _analyzer.Estimate(
                aggregate.EventCount, aggregate.SumMagnitude, catalogYears, completeness, target, horizon,
                config.MinReliableEvents, config.BValueMin, config.BValueMax);

            results.Add(new CellHazardResult(key, grid.CenterLatitude(key), grid.CenterLongitude(key), hazard));
        }

        return results;
    }

    private double ComputeCatalogYears()
    {
        long? earliest = MinNullable(
            _repository.EarliestOriginTimeUnixMs(EarthquakeSourceNames.USGS),
            _repository.EarliestOriginTimeUnixMs(EarthquakeSourceNames.EMSC));
        long? latest = MaxNullable(
            _repository.LatestOriginTimeUnixMs(EarthquakeSourceNames.USGS),
            _repository.LatestOriginTimeUnixMs(EarthquakeSourceNames.EMSC));

        double years = 1.0;
        if (earliest.HasValue && latest.HasValue && latest.Value > earliest.Value)
        {
            years = (latest.Value - earliest.Value) / MILLISECONDS_PER_YEAR;
        }
        return years;
    }

    private static long? MinNullable(long? a, long? b)
    {
        long? result = a;
        if (!a.HasValue || (b.HasValue && b.Value < a.Value))
        {
            result = b;
        }
        return result;
    }

    private static long? MaxNullable(long? a, long? b)
    {
        long? result = a;
        if (!a.HasValue || (b.HasValue && b.Value > a.Value))
        {
            result = b;
        }
        return result;
    }
}
