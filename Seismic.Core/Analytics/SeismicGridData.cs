using System.Collections.Generic;

/// <summary>
/// Result of aggregating the whole catalog into the grid: every active cell with its time series,
/// plus the binning parameters needed to turn a bin index back into a date range.
/// </summary>
public class SeismicGridData
{
    public double CellSizeDegrees { get; }
    public long BinDurationMs { get; }
    public int BinCount { get; }
    public IReadOnlyDictionary<GridCellKey, CellTimeSeries> Cells { get; }

    public SeismicGridData(
        double cellSizeDegrees,
        long binDurationMs,
        int binCount,
        IReadOnlyDictionary<GridCellKey, CellTimeSeries> cells)
    {
        CellSizeDegrees = cellSizeDegrees;
        BinDurationMs = binDurationMs;
        BinCount = binCount;
        Cells = cells;
    }
}
