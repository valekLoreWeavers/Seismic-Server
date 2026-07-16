using System;

/// <summary>
/// Identifies a cell of the equirectangular seismic grid. Indices are zero-based from the south
/// pole (latitude) and the antimeridian (longitude), matching the SQL aggregation convention.
/// </summary>
public readonly struct GridCellKey : IEquatable<GridCellKey>
{
    public readonly int LatIndex;
    public readonly int LonIndex;

    public GridCellKey(int latIndex, int lonIndex)
    {
        LatIndex = latIndex;
        LonIndex = lonIndex;
    }

    public bool Equals(GridCellKey other)
    {
        return LatIndex == other.LatIndex && LonIndex == other.LonIndex;
    }

    public override bool Equals(object obj)
    {
        return obj is GridCellKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (LatIndex * 397) ^ LonIndex;
    }
}
