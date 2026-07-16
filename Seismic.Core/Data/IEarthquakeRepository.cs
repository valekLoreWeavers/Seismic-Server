using System.Collections.Generic;

/// <summary>
/// Local persistence facade over the unified earthquake catalog. Methods are synchronous
/// (pure SQLite); callers that run during gameplay offload them onto a worker thread via UniTask.
/// </summary>
public interface IEarthquakeRepository
{
    void Initialize();

    /// <summary>Insert-or-replace by natural key. Returns the number of affected rows.</summary>
    int UpsertMany(IReadOnlyList<EarthquakeRecord> records);

    IReadOnlyList<EarthquakeRecord> Query(EarthquakeQuery query);

    long Count();

    /// <summary>Newest origin time stored for a source, or null when none — used to resume sync.</summary>
    long? LatestOriginTimeUnixMs(string source);

    /// <summary>Oldest origin time stored for a source, or null when none — used to extend backfill.</summary>
    long? EarliestOriginTimeUnixMs(string source);

    /// <summary>
    /// SQL-side aggregation into (spatial cell × time bin) buckets — event count and peak magnitude
    /// per bucket. Avoids loading millions of rows for analytics.
    /// </summary>
    IReadOnlyList<CellBinAggregate> AggregateCellBins(double cellSizeDegrees, long binDurationMs, long epochMs, double minMagnitude);

    /// <summary>Per-cell magnitude totals (count, magnitude sum, peak) for Gutenberg–Richter / Poisson.</summary>
    IReadOnlyList<CellMagnitudeAggregate> AggregateCellMagnitudes(double cellSizeDegrees, double minMagnitude);

    /// <summary>As above, restricted to a time window [fromUnixMs, toUnixMs) — used for train/test backtesting.</summary>
    IReadOnlyList<CellMagnitudeAggregate> AggregateCellMagnitudesInRange(double cellSizeDegrees, double minMagnitude, long fromUnixMs, long toUnixMs);

    /// <summary>
    /// Compact time-ordered event stream (time, position, magnitude) at or above a magnitude floor,
    /// optionally within [fromUnixMs, toUnixMs). Feeds Gardner–Knopoff declustering, which needs the
    /// individual events the per-cell aggregates hide.
    /// </summary>
    IReadOnlyList<HazardEventRow> QueryHazardEvents(double minMagnitude, long? fromUnixMs, long? toUnixMs);
}
