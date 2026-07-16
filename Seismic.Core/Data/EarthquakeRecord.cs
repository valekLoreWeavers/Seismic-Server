using SQLite;

/// <summary>
/// Unified seismic event row shared by every source (USGS, EMSC). One physical quake
/// reported by two catalogs produces two rows that are later linked through <see cref="ClusterId"/>.
/// Times are stored as Unix milliseconds (UTC) so range queries stay index-friendly and
/// culture-independent.
/// </summary>
public class EarthquakeRecord
{
    /// <summary>Natural primary key "{Source}:{SourceEventId}" — makes re-imports idempotent.</summary>
    [PrimaryKey]
    public string Id { get; set; }

    [Indexed]
    public string Source { get; set; }

    public string SourceEventId { get; set; }

    [Indexed]
    public long OriginTimeUnixMs { get; set; }

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public double DepthKm { get; set; }

    [Indexed]
    public double Magnitude { get; set; }

    public string MagnitudeType { get; set; }

    public string Place { get; set; }

    public long UpdatedTimeUnixMs { get; set; }

    /// <summary>Cross-source dedup group id. Null until the deduplicator clusters the row.</summary>
    [Indexed]
    public string ClusterId { get; set; }

    public static string BuildId(string source, string sourceEventId)
    {
        return source + ":" + sourceEventId;
    }
}
