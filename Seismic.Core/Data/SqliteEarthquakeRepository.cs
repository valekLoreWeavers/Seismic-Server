using System;
using System.Collections.Generic;
using System.Text;
using SQLite;

/// <summary>
/// SQLite-backed <see cref="IEarthquakeRepository"/> for the server. Adapted from the Unity
/// implementation: the database path is supplied by the caller (the Unity version resolved it from
/// <c>Application.persistentDataPath</c>), and the Zenject <c>IInitializable</c> hook is replaced by
/// a plain <see cref="Initialize"/>. Every SQL statement is identical to the Unity version, so the
/// aggregates — and therefore every downstream number — match exactly.
/// </summary>
public class SqliteEarthquakeRepository : IEarthquakeRepository, IDisposable
{
    private readonly string _databasePath;
    private SQLiteConnection _connection;

    public SqliteEarthquakeRepository(string databasePath)
    {
        if (string.IsNullOrEmpty(databasePath))
        {
            throw new ArgumentException("Database path must be provided.", nameof(databasePath));
        }
        _databasePath = databasePath;
    }

    public void Initialize()
    {
        if (_connection != null)
            return;

        _connection = new SQLiteConnection(
            _databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
        _connection.CreateTable<EarthquakeRecord>();
    }

    public int UpsertMany(IReadOnlyList<EarthquakeRecord> records)
    {
        int affected = 0;

        if (records == null || records.Count == 0)
        {
            return affected;
        }

        EnsureConnection();
        _connection.RunInTransaction(() =>
        {
            for (int i = 0; i < records.Count; i++)
            {
                affected += _connection.InsertOrReplace(records[i]);
            }
        });

        return affected;
    }

    public IReadOnlyList<EarthquakeRecord> Query(EarthquakeQuery query)
    {
        EnsureConnection();

        StringBuilder sql = new StringBuilder("SELECT * FROM EarthquakeRecord");
        List<object> args = new List<object>();
        List<string> clauses = new List<string>();

        if (query.FromUnixMs.HasValue)
        {
            clauses.Add("OriginTimeUnixMs >= ?");
            args.Add(query.FromUnixMs.Value);
        }
        if (query.ToUnixMs.HasValue)
        {
            clauses.Add("OriginTimeUnixMs <= ?");
            args.Add(query.ToUnixMs.Value);
        }
        if (query.MinMagnitude.HasValue)
        {
            clauses.Add("Magnitude >= ?");
            args.Add(query.MinMagnitude.Value);
        }
        if (query.MaxMagnitude.HasValue)
        {
            clauses.Add("Magnitude <= ?");
            args.Add(query.MaxMagnitude.Value);
        }
        if (query.MinDepthKm.HasValue)
        {
            clauses.Add("DepthKm >= ?");
            args.Add(query.MinDepthKm.Value);
        }
        if (query.MaxDepthKm.HasValue)
        {
            clauses.Add("DepthKm <= ?");
            args.Add(query.MaxDepthKm.Value);
        }
        if (query.MinLatitude.HasValue)
        {
            clauses.Add("Latitude >= ?");
            args.Add(query.MinLatitude.Value);
        }
        if (query.MaxLatitude.HasValue)
        {
            clauses.Add("Latitude <= ?");
            args.Add(query.MaxLatitude.Value);
        }
        if (query.MinLongitude.HasValue)
        {
            clauses.Add("Longitude >= ?");
            args.Add(query.MinLongitude.Value);
        }
        if (query.MaxLongitude.HasValue)
        {
            clauses.Add("Longitude <= ?");
            args.Add(query.MaxLongitude.Value);
        }
        if (!string.IsNullOrEmpty(query.Source))
        {
            clauses.Add("Source = ?");
            args.Add(query.Source);
        }

        if (clauses.Count > 0)
        {
            sql.Append(" WHERE ").Append(string.Join(" AND ", clauses));
        }

        sql.Append(" ORDER BY OriginTimeUnixMs DESC");

        if (query.Limit.HasValue)
        {
            sql.Append(" LIMIT ?");
            args.Add(query.Limit.Value);
        }

        return _connection.Query<EarthquakeRecord>(sql.ToString(), args.ToArray());
    }

    public long Count()
    {
        EnsureConnection();
        return _connection.ExecuteScalar<long>("SELECT COUNT(*) FROM EarthquakeRecord");
    }

    public IReadOnlyList<CellBinAggregate> AggregateCellBins(double cellSizeDegrees, long binDurationMs, long epochMs, double minMagnitude)
    {
        EnsureConnection();

        // Offset lat/lon to be non-negative so integer truncation equals floor without needing FLOOR().
        string sql =
            "SELECT CAST((Latitude + 90.0) / ? AS INTEGER) AS ClatIndex, " +
            "CAST((Longitude + 180.0) / ? AS INTEGER) AS ClonIndex, " +
            "CAST((OriginTimeUnixMs - ?) / ? AS INTEGER) AS BinIndex, " +
            "COUNT(*) AS EventCount, MAX(Magnitude) AS MaxMagnitude " +
            "FROM EarthquakeRecord WHERE Magnitude >= ? " +
            "GROUP BY ClatIndex, ClonIndex, BinIndex";

        return _connection.Query<CellBinAggregate>(
            sql, cellSizeDegrees, cellSizeDegrees, epochMs, binDurationMs, minMagnitude);
    }

    public IReadOnlyList<CellMagnitudeAggregate> AggregateCellMagnitudes(double cellSizeDegrees, double minMagnitude)
    {
        EnsureConnection();

        string sql =
            "SELECT CAST((Latitude + 90.0) / ? AS INTEGER) AS ClatIndex, " +
            "CAST((Longitude + 180.0) / ? AS INTEGER) AS ClonIndex, " +
            "COUNT(*) AS EventCount, SUM(Magnitude) AS SumMagnitude, MAX(Magnitude) AS MaxMagnitude " +
            "FROM EarthquakeRecord WHERE Magnitude >= ? " +
            "GROUP BY ClatIndex, ClonIndex";

        return _connection.Query<CellMagnitudeAggregate>(sql, cellSizeDegrees, cellSizeDegrees, minMagnitude);
    }

    public IReadOnlyList<CellMagnitudeAggregate> AggregateCellMagnitudesInRange(double cellSizeDegrees, double minMagnitude, long fromUnixMs, long toUnixMs)
    {
        EnsureConnection();

        string sql =
            "SELECT CAST((Latitude + 90.0) / ? AS INTEGER) AS ClatIndex, " +
            "CAST((Longitude + 180.0) / ? AS INTEGER) AS ClonIndex, " +
            "COUNT(*) AS EventCount, SUM(Magnitude) AS SumMagnitude, MAX(Magnitude) AS MaxMagnitude " +
            "FROM EarthquakeRecord WHERE Magnitude >= ? AND OriginTimeUnixMs >= ? AND OriginTimeUnixMs < ? " +
            "GROUP BY ClatIndex, ClonIndex";

        return _connection.Query<CellMagnitudeAggregate>(sql, cellSizeDegrees, cellSizeDegrees, minMagnitude, fromUnixMs, toUnixMs);
    }

    public IReadOnlyList<HazardEventRow> QueryHazardEvents(double minMagnitude, long? fromUnixMs, long? toUnixMs)
    {
        EnsureConnection();

        StringBuilder sql = new StringBuilder(
            "SELECT OriginTimeUnixMs, Latitude, Longitude, Magnitude FROM EarthquakeRecord WHERE Magnitude >= ?");
        List<object> args = new List<object> { minMagnitude };

        if (fromUnixMs.HasValue)
        {
            sql.Append(" AND OriginTimeUnixMs >= ?");
            args.Add(fromUnixMs.Value);
        }
        if (toUnixMs.HasValue)
        {
            sql.Append(" AND OriginTimeUnixMs < ?");
            args.Add(toUnixMs.Value);
        }

        sql.Append(" ORDER BY OriginTimeUnixMs ASC");

        return _connection.Query<HazardEventRow>(sql.ToString(), args.ToArray());
    }

    /// <summary>
    /// Server-only: selects epicentres for the Events layer. When the filtered set fits within
    /// <paramref name="cap"/> (e.g. <see cref="int.MaxValue"/> for "no limit"), every matching event
    /// is returned. Otherwise the result is decimated: every event at or above
    /// <paramref name="majorMagnitude"/> is kept, the remainder is a systematic time-ordered sample,
    /// and majors win when the cap trims. Filters on magnitude, time, bounding box, depth and source.
    /// </summary>
    public EventSelection SelectEventsForVisualization(
        long? fromUnixMs, long? toUnixMs, double minMagnitude,
        double? minLatitude, double? maxLatitude, double? minLongitude, double? maxLongitude,
        double? minDepthKm, double? maxDepthKm, string source,
        double majorMagnitude, int cap)
    {
        EnsureConnection();

        List<string> clauses = new List<string> { "Magnitude >= ?" };
        List<object> filterArgs = new List<object> { minMagnitude };
        if (fromUnixMs.HasValue) { clauses.Add("OriginTimeUnixMs >= ?"); filterArgs.Add(fromUnixMs.Value); }
        if (toUnixMs.HasValue) { clauses.Add("OriginTimeUnixMs <= ?"); filterArgs.Add(toUnixMs.Value); }
        if (minLatitude.HasValue) { clauses.Add("Latitude >= ?"); filterArgs.Add(minLatitude.Value); }
        if (maxLatitude.HasValue) { clauses.Add("Latitude <= ?"); filterArgs.Add(maxLatitude.Value); }
        if (minLongitude.HasValue) { clauses.Add("Longitude >= ?"); filterArgs.Add(minLongitude.Value); }
        if (maxLongitude.HasValue) { clauses.Add("Longitude <= ?"); filterArgs.Add(maxLongitude.Value); }
        if (minDepthKm.HasValue) { clauses.Add("DepthKm >= ?"); filterArgs.Add(minDepthKm.Value); }
        if (maxDepthKm.HasValue) { clauses.Add("DepthKm <= ?"); filterArgs.Add(maxDepthKm.Value); }
        if (!string.IsNullOrEmpty(source)) { clauses.Add("Source = ?"); filterArgs.Add(source); }
        string where = "WHERE " + string.Join(" AND ", clauses);

        long matched = _connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM EarthquakeRecord " + where, filterArgs.ToArray());

        int safeCap = cap > 0 ? cap : 1;
        List<EventPointRow> events;

        if (matched <= safeCap)
        {
            // Whole filtered set fits — return all of it (no decimation).
            string sql = "SELECT Latitude, Longitude, Magnitude, OriginTimeUnixMs, DepthKm FROM EarthquakeRecord " +
                         where + " ORDER BY OriginTimeUnixMs";
            events = _connection.Query<EventPointRow>(sql, filterArgs.ToArray());
        }
        else
        {
            long stride = (matched + safeCap - 1) / safeCap; // ceil(matched / cap)
            if (stride < 1) stride = 1;

            string sql =
                "SELECT Latitude, Longitude, Magnitude, OriginTimeUnixMs, DepthKm FROM (" +
                "SELECT Latitude, Longitude, Magnitude, OriginTimeUnixMs, DepthKm, " +
                "ROW_NUMBER() OVER (ORDER BY OriginTimeUnixMs) AS rn " +
                "FROM EarthquakeRecord " + where +
                ") WHERE Magnitude >= ? OR (rn % ?) = 0 " +
                "ORDER BY CASE WHEN Magnitude >= ? THEN 0 ELSE 1 END, OriginTimeUnixMs " +
                "LIMIT ?";

            List<object> args = new List<object>(filterArgs) { majorMagnitude, stride, majorMagnitude, safeCap };
            events = _connection.Query<EventPointRow>(sql, args.ToArray());
        }

        return new EventSelection
        {
            Matched = matched,
            MinMagnitudeApplied = minMagnitude,
            Events = events
        };
    }

    public long? LatestOriginTimeUnixMs(string source)
    {
        return BoundaryOriginTime(source, descending: true);
    }

    public long? EarliestOriginTimeUnixMs(string source)
    {
        return BoundaryOriginTime(source, descending: false);
    }

    public void Dispose()
    {
        if (_connection != null)
        {
            _connection.Dispose();
            _connection = null;
        }
    }

    private long? BoundaryOriginTime(string source, bool descending)
    {
        EnsureConnection();

        string order = descending ? "DESC" : "ASC";
        List<EarthquakeRecord> rows = _connection.Query<EarthquakeRecord>(
            "SELECT * FROM EarthquakeRecord WHERE Source = ? ORDER BY OriginTimeUnixMs " + order + " LIMIT 1",
            source);

        long? result = null;
        if (rows.Count > 0)
        {
            result = rows[0].OriginTimeUnixMs;
        }
        return result;
    }

    private void EnsureConnection()
    {
        if (_connection == null)
        {
            Initialize();
        }
    }
}
