/// <summary>
/// Lightweight projection of an earthquake row used by the declustering + hazard aggregation path:
/// only the fields Gardner–Knopoff and Gutenberg–Richter need (time, position, magnitude). Mapped by
/// sqlite-net from a narrow SELECT so we don't materialise the full <see cref="EarthquakeRecord"/>
/// (strings, ids) for every event in the completeness set.
/// </summary>
public class HazardEventRow
{
    public long OriginTimeUnixMs { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Magnitude { get; set; }
}
