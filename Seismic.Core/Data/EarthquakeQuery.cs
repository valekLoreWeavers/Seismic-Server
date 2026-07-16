/// <summary>
/// Filter passed to the repository when reading records back for analysis or visualization.
/// All fields are optional — null means "no bound on this dimension".
/// </summary>
public struct EarthquakeQuery
{
    public long? FromUnixMs;
    public long? ToUnixMs;
    public double? MinMagnitude;
    public double? MaxMagnitude;
    public double? MinDepthKm;
    public double? MaxDepthKm;
    public double? MinLatitude;
    public double? MaxLatitude;
    public double? MinLongitude;
    public double? MaxLongitude;
    public string Source;
    public int? Limit;
}
