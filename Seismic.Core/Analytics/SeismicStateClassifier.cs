using System;

/// <summary>
/// Discretizes a cell's per-bin event counts into Low/Medium/High states using the cell's own
/// terciles. Per-cell (relative) thresholds make a "high" year mean high for that region, so the
/// Markov chain captures local dynamics rather than the global activity scale.
/// </summary>
public class SeismicStateClassifier
{
    public ActivityState[] Classify(int[] counts)
    {
        int n = counts.Length;
        ActivityState[] states = new ActivityState[n];

        if (n > 0)
        {
            int[] sorted = (int[])counts.Clone();
            Array.Sort(sorted);
            int p33 = sorted[(int)(0.33 * (n - 1))];
            int p66 = sorted[(int)(0.66 * (n - 1))];

            for (int i = 0; i < n; i++)
            {
                int c = counts[i];
                if (c <= p33)
                {
                    states[i] = ActivityState.Low;
                }
                else if (c <= p66)
                {
                    states[i] = ActivityState.Medium;
                }
                else
                {
                    states[i] = ActivityState.High;
                }
            }
        }

        return states;
    }
}
