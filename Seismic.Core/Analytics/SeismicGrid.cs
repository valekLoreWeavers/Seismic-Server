/// <summary>
/// Equirectangular lat/lon grid over the globe. Pure coordinate math shared by the aggregator and
/// the future hazard-map / region-selection UI. Cells are equal in degrees (not in area) — adequate
/// for regional analysis; the area caveat is worth a sentence in the write-up.
/// </summary>
public class SeismicGrid
{
    private readonly double _cellSizeDegrees;

    public SeismicGrid(double cellSizeDegrees)
    {
        _cellSizeDegrees = cellSizeDegrees;
    }

    public double CellSizeDegrees => _cellSizeDegrees;

    public GridCellKey CellOf(double latitude, double longitude)
    {
        int latIndex = (int)((latitude + 90.0) / _cellSizeDegrees);
        int lonIndex = (int)((longitude + 180.0) / _cellSizeDegrees);
        return new GridCellKey(latIndex, lonIndex);
    }

    public double CenterLatitude(GridCellKey key)
    {
        return key.LatIndex * _cellSizeDegrees - 90.0 + _cellSizeDegrees * 0.5;
    }

    public double CenterLongitude(GridCellKey key)
    {
        return key.LonIndex * _cellSizeDegrees - 180.0 + _cellSizeDegrees * 0.5;
    }
}
