/// <summary>
/// Narrow projection of an earthquake used by the Events-visualization endpoint: only the five
/// fields the globe renderer draws. Mapped by sqlite-net from a decimated SELECT so the server never
/// serialises millions of full records to the thin client.
/// </summary>
public class EventPointRow
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Magnitude { get; set; }
    public long OriginTimeUnixMs { get; set; }
    public double DepthKm { get; set; }
}

/// <summary>Outcome of a decimated event selection: how many matched the filter and the sampled rows.</summary>
public class EventSelection
{
    public long Matched { get; set; }
    public double MinMagnitudeApplied { get; set; }
    public System.Collections.Generic.IReadOnlyList<EventPointRow> Events { get; set; }
}
