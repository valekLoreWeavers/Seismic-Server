/// <summary>
/// Hazard estimate for one cell together with its geographic centre — the unit the hazard map
/// renders and the region panel reads.
/// </summary>
public readonly struct CellHazardResult
{
    public readonly GridCellKey Key;
    public readonly double CenterLatitude;
    public readonly double CenterLongitude;
    public readonly CellHazard Hazard;

    public CellHazardResult(GridCellKey key, double centerLatitude, double centerLongitude, CellHazard hazard)
    {
        Key = key;
        CenterLatitude = centerLatitude;
        CenterLongitude = centerLongitude;
        Hazard = hazard;
    }
}
