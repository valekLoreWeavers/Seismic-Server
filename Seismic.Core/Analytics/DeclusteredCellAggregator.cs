using System.Collections.Generic;

/// <summary>
/// Produces per-cell magnitude aggregates (the same <see cref="CellMagnitudeAggregate"/> the SQL path
/// returns) from the <em>declustered</em> catalog: loads the completeness-level events, runs
/// Gardner–Knopoff to drop aftershocks and coincident cross-source duplicates, then bins the
/// surviving mainshocks into grid cells. Drop-in replacement for
/// <c>IEarthquakeRepository.AggregateCellMagnitudes[InRange]</c> so nothing downstream changes.
/// Runs synchronously over the DB; callers offload it onto a worker thread.
/// </summary>
public class DeclusteredCellAggregator
{
    private readonly IEarthquakeRepository _repository;
    private readonly GardnerKnopoffDeclusterer _declusterer;

    public DeclusteredCellAggregator(IEarthquakeRepository repository, GardnerKnopoffDeclusterer declusterer)
    {
        _repository = repository;
        _declusterer = declusterer;
    }

    public IReadOnlyList<CellMagnitudeAggregate> Aggregate(
        double cellSizeDegrees, double minMagnitude, double windowScale, long? fromUnixMs, long? toUnixMs)
    {
        IReadOnlyList<HazardEventRow> events = _repository.QueryHazardEvents(minMagnitude, fromUnixMs, toUnixMs);
        bool[] isMainshock = _declusterer.MarkMainshocks(events, windowScale);

        Dictionary<long, CellMagnitudeAggregate> byCell = new Dictionary<long, CellMagnitudeAggregate>();
        for (int i = 0; i < events.Count; i++)
        {
            if (isMainshock[i])
            {
                HazardEventRow row = events[i];
                int latIndex = (int)((row.Latitude + 90.0) / cellSizeDegrees);
                int lonIndex = (int)((row.Longitude + 180.0) / cellSizeDegrees);
                long packedKey = ((long)latIndex << 32) ^ (uint)lonIndex;

                if (!byCell.TryGetValue(packedKey, out CellMagnitudeAggregate aggregate))
                {
                    aggregate = new CellMagnitudeAggregate
                    {
                        ClatIndex = latIndex,
                        ClonIndex = lonIndex,
                        EventCount = 0,
                        SumMagnitude = 0.0,
                        MaxMagnitude = double.NegativeInfinity
                    };
                    byCell[packedKey] = aggregate;
                }

                aggregate.EventCount++;
                aggregate.SumMagnitude += row.Magnitude;
                if (row.Magnitude > aggregate.MaxMagnitude)
                {
                    aggregate.MaxMagnitude = row.Magnitude;
                }
            }
        }

        return new List<CellMagnitudeAggregate>(byCell.Values);
    }
}
