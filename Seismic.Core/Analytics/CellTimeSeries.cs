/// <summary>
/// Per-cell activity over time: event count and peak magnitude for each time bin. This is the
/// common input the stochastic models consume — Markov (states from counts), Poisson (rate from
/// total), Gutenberg–Richter (needs the magnitude distribution, added later).
/// </summary>
public class CellTimeSeries
{
    public GridCellKey Key { get; }
    public int[] Counts { get; }
    public double[] MaxMagnitudes { get; }
    public int TotalCount { get; set; }

    public CellTimeSeries(GridCellKey key, int binCount)
    {
        Key = key;
        Counts = new int[binCount];
        MaxMagnitudes = new double[binCount];
    }
}
