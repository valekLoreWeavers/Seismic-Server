/// <summary>
/// Per-cell magnitude summary used to fit Gutenberg–Richter and the Poisson rate: event count and
/// magnitude sum (→ mean magnitude → b-value), plus the peak magnitude observed.
/// </summary>
public class CellMagnitudeAggregate
{
    public int ClatIndex { get; set; }
    public int ClonIndex { get; set; }
    public int EventCount { get; set; }
    public double SumMagnitude { get; set; }
    public double MaxMagnitude { get; set; }
}
