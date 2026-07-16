using System.Collections.Concurrent;
using System.Diagnostics;
using Seismic.Api.Contracts;

namespace Seismic.Api.Services;

/// <summary>
/// Server-side owner of the analytical core. Wires the copied Rust-free services (repository →
/// declustering → hazard) exactly as the Unity <c>ProjectInstaller</c> did, and caches the expensive
/// full-catalog hazard computation by (target, horizon) so only the first request pays the ~1.5 min
/// cost. All science lives in <c>Seismic.Core</c>; this class only orchestrates and caches.
/// </summary>
public sealed class SeismicAnalysisService
{
    private const double MillisecondsPerYear = 365.25 * 86400000.0;

    // Events below this magnitude are still sampled; events at/above it are always shown (only
    // relevant when the caller asks for a cap smaller than the matched set).
    private const double EventsMajorMagnitude = 6.0;

    private readonly SeismicGridConfig _config;
    private readonly SqliteEarthquakeRepository _repository;
    private readonly SeismicHazardService _hazardService;
    private readonly SeismicAggregator _aggregator;
    private readonly MarkovAnalyzer _markov;
    private readonly BacktestService _backtestService;
    private readonly SeismicGrid _grid;

    private readonly ConcurrentDictionary<string, CachedHazard> _hazardCache = new();
    private readonly ConcurrentDictionary<string, BacktestResponse> _backtestCache = new();
    private readonly object _computeLock = new();
    private readonly object _gridLock = new();
    private SeismicGridData? _gridData;

    public SeismicAnalysisService(SeismicGridConfig config, string databasePath)
    {
        _config = config;
        _repository = new SqliteEarthquakeRepository(databasePath);

        HazardAnalyzer analyzer = new HazardAnalyzer();
        GardnerKnopoffDeclusterer declusterer = new GardnerKnopoffDeclusterer();
        DeclusteredCellAggregator declusteredAggregator = new DeclusteredCellAggregator(_repository, declusterer);
        _hazardService = new SeismicHazardService(_repository, analyzer, declusteredAggregator);
        _aggregator = new SeismicAggregator(_repository);
        _markov = new MarkovAnalyzer();
        _backtestService = new BacktestService(_repository, analyzer, declusteredAggregator);
        _grid = new SeismicGrid(config.CellSizeDegrees);
    }

    public SeismicGridConfig Config => _config;

    public void Initialize()
    {
        _repository.Initialize();
    }

    public long EventCount()
    {
        return _repository.Count();
    }

    public IReadOnlyCollection<string> WarmKeys()
    {
        return _hazardCache.Keys.ToArray();
    }

    /// <summary>Computes (or returns cached) the full hazard grid for the given target/horizon.</summary>
    public HazardResponse GetHazard(double target, double horizon)
    {
        string key = CacheKey(target, horizon);

        if (_hazardCache.TryGetValue(key, out CachedHazard? cached))
        {
            return Build(cached, target, horizon, fromCache: true);
        }

        // One heavy computation at a time; a second caller for the same key waits and hits the cache.
        lock (_computeLock)
        {
            if (_hazardCache.TryGetValue(key, out cached))
            {
                return Build(cached, target, horizon, fromCache: true);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            IReadOnlyList<CellHazardResult> results = _hazardService.ComputeAll(_config, target, horizon);
            stopwatch.Stop();

            List<HazardCellDto> cells = new List<HazardCellDto>(results.Count);
            for (int i = 0; i < results.Count; i++)
            {
                CellHazardResult r = results[i];
                cells.Add(new HazardCellDto(
                    r.Key.LatIndex,
                    r.Key.LonIndex,
                    r.CenterLatitude,
                    r.CenterLongitude,
                    Finite(r.Hazard.BValue),
                    Finite(r.Hazard.AnnualRateTarget),
                    Finite(r.Hazard.Probability),
                    Finite(r.Hazard.ReturnPeriodYears),
                    r.Hazard.IsValid));
            }

            cached = new CachedHazard(cells, CatalogYears(), stopwatch.ElapsedMilliseconds);
            _hazardCache[key] = cached;
            return Build(cached, target, horizon, fromCache: false);
        }
    }

    /// <summary>Region-panel data for the cell containing (lat, lon) — the server-side OnPointPicked.</summary>
    public CellResponse GetCell(double lat, double lon, double target, double horizon)
    {
        GridCellKey key = _grid.CellOf(lat, lon);
        CellKeyDto cellKey = new CellKeyDto(key.LatIndex, key.LonIndex);
        double centerLat = _grid.CenterLatitude(key);
        double centerLon = _grid.CenterLongitude(key);

        SeismicGridData grid = EnsureGridData();
        if (!grid.Cells.TryGetValue(key, out CellTimeSeries? series))
        {
            // No activity in this cell — matches the Unity panel's Hide path.
            return new CellResponse(centerLat, centerLon, cellKey, 0, null, null);
        }

        CellHazardDto hazardDto = FindCellHazard(key, target, horizon);
        MarkovModel model = _markov.BuildFor(series);
        MarkovDto markovDto = new MarkovDto((int)model.CurrentState, model.CurrentState.ToString(), ToJagged(model.TransitionMatrix));

        return new CellResponse(centerLat, centerLon, cellKey, series.TotalCount, hazardDto, markovDto);
    }

    /// <summary>Retrospective forecast validation for (target, splitYear); cached by that pair.</summary>
    public BacktestResponse RunBacktest(double target, int splitYear)
    {
        string key = target.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" + splitYear;
        if (_backtestCache.TryGetValue(key, out BacktestResponse? cached))
        {
            return cached;
        }

        lock (_computeLock)
        {
            if (_backtestCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            long split = EarthquakeTimeUtil.ToUnixMs(new DateTime(splitYear, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            long now = EarthquakeTimeUtil.ToUnixMs(DateTime.UtcNow);
            BacktestResult result = _backtestService.Run(_config, split, now, target);

            List<ReliabilityBinDto> reliability = new List<ReliabilityBinDto>(result.Bins.Length);
            for (int i = 0; i < result.Bins.Length; i++)
            {
                ReliabilityBin bin = result.Bins[i];
                reliability.Add(new ReliabilityBinDto(Finite(bin.MeanPredicted), Finite(bin.ObservedFrequency), bin.Count));
            }

            BacktestResponse response = new BacktestResponse(
                Finite(result.BrierScore),
                Finite(result.BrierSkillScore),
                result.CellsTested,
                Finite(result.BaseRate),
                reliability);
            _backtestCache[key] = response;
            return response;
        }
    }

    /// <summary>
    /// Epicentres for the Events layer. <paramref name="cap"/> caps the returned count (pass
    /// <see cref="int.MaxValue"/> for no limit — returns the full filtered set); decimation only kicks
    /// in when the matched set exceeds the cap.
    /// </summary>
    public EventsResponse GetEvents(long? fromUnixMs, long? toUnixMs, double minMagnitude,
        double? minLat, double? maxLat, double? minLon, double? maxLon,
        double? minDepth, double? maxDepth, string? source, int cap)
    {
        int safeCap = cap > 0 ? cap : 1;
        EventSelection sel = _repository.SelectEventsForVisualization(
            fromUnixMs, toUnixMs, minMagnitude, minLat, maxLat, minLon, maxLon,
            minDepth, maxDepth, source, EventsMajorMagnitude, safeCap);

        List<EventPointDto> events = new List<EventPointDto>(sel.Events.Count);
        for (int i = 0; i < sel.Events.Count; i++)
        {
            EventPointRow r = sel.Events[i];
            events.Add(new EventPointDto(r.Latitude, r.Longitude, r.Magnitude, r.OriginTimeUnixMs, r.DepthKm));
        }

        EventsMetaDto meta = new EventsMetaDto(sel.Matched, events.Count, sel.Matched > events.Count, sel.MinMagnitudeApplied);
        return new EventsResponse(meta, events);
    }

    // The catalog→grid time-series aggregation is independent of target/horizon, so build it once
    // and reuse across every cell click (mirrors _gridData being cached per recompute in Unity).
    private SeismicGridData EnsureGridData()
    {
        if (_gridData != null)
        {
            return _gridData;
        }
        lock (_gridLock)
        {
            _gridData ??= _aggregator.Build(_config);
            return _gridData;
        }
    }

    private CellHazardDto FindCellHazard(GridCellKey key, double target, double horizon)
    {
        HazardResponse hazard = GetHazard(target, horizon);
        for (int i = 0; i < hazard.Cells.Count; i++)
        {
            HazardCellDto c = hazard.Cells[i];
            if (c.LatIndex == key.LatIndex && c.LonIndex == key.LonIndex)
            {
                return new CellHazardDto(c.B, c.Rate, c.P, c.Ret, c.Valid);
            }
        }
        // Cell has activity but no reliable hazard fit — matches Unity's default (invalid) CellHazard.
        return new CellHazardDto(0.0, 0.0, 0.0, 0.0, false);
    }

    private static double[][] ToJagged(double[,] matrix)
    {
        int rows = matrix.GetLength(0);
        int cols = matrix.GetLength(1);
        double[][] result = new double[rows][];
        for (int r = 0; r < rows; r++)
        {
            result[r] = new double[cols];
            for (int c = 0; c < cols; c++)
            {
                result[r][c] = matrix[r, c];
            }
        }
        return result;
    }

    private HazardResponse Build(CachedHazard cached, double target, double horizon, bool fromCache)
    {
        HazardMetaDto meta = new HazardMetaDto(
            target,
            horizon,
            _config.CellSizeDegrees,
            _config.CompletenessMagnitude,
            _config.EnableDeclustering,
            cached.CatalogYears,
            cached.Cells.Count,
            cached.ComputedMs,
            fromCache);
        return new HazardResponse(meta, cached.Cells);
    }

    private double CatalogYears()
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
            years = (latest.Value - earliest.Value) / MillisecondsPerYear;
        }
        return years;
    }

    private static string CacheKey(double target, double horizon)
    {
        return target.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" +
               horizon.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    // Non-finite doubles (e.g. an invalid cell's infinite return period) are not valid JSON numbers;
    // clamp to 0 so the payload stays clean. Callers gate on the cell's `valid` flag.
    private static double Finite(double value)
    {
        return double.IsFinite(value) ? value : 0.0;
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

    private sealed record CachedHazard(IReadOnlyList<HazardCellDto> Cells, double CatalogYears, long ComputedMs);
}
