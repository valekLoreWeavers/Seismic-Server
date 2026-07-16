/// <summary>
/// One (spatial cell × time bin) bucket produced by the SQL aggregation query. Indices are
/// zero-based: latitude from the south pole, longitude from the antimeridian, time from the epoch.
/// </summary>
public class CellBinAggregate
{
    public int ClatIndex { get; set; }
    public int ClonIndex { get; set; }
    public int BinIndex { get; set; }
    public int EventCount { get; set; }
    public double MaxMagnitude { get; set; }
}
