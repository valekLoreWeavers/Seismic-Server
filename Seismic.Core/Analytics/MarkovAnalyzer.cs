/// <summary>
/// Fits a <see cref="MarkovModel"/> for a cell: classify each bin into a state, count observed
/// state-to-state transitions, then normalize each row to probabilities (a row with no observed
/// transitions falls back to a uniform prior).
/// </summary>
public class MarkovAnalyzer
{
    private readonly SeismicStateClassifier _classifier = new SeismicStateClassifier();

    public MarkovModel BuildFor(CellTimeSeries series)
    {
        ActivityState[] states = _classifier.Classify(series.Counts);
        int n = MarkovModel.STATE_COUNT;

        int[,] transitionCounts = new int[n, n];
        for (int i = 1; i < states.Length; i++)
        {
            transitionCounts[(int)states[i - 1], (int)states[i]]++;
        }

        double[,] transition = new double[n, n];
        for (int from = 0; from < n; from++)
        {
            int rowSum = 0;
            for (int to = 0; to < n; to++)
            {
                rowSum += transitionCounts[from, to];
            }

            for (int to = 0; to < n; to++)
            {
                transition[from, to] = rowSum > 0
                    ? (double)transitionCounts[from, to] / rowSum
                    : 1.0 / n;
            }
        }

        ActivityState current = states.Length > 0 ? states[states.Length - 1] : ActivityState.Low;
        return new MarkovModel(transition, current);
    }
}
