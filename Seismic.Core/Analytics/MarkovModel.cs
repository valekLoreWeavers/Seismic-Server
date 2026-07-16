/// <summary>
/// A fitted 3-state Markov chain for one cell: the row-stochastic transition matrix plus the current
/// (most recent) state. Provides the probabilistic forecasts — next-bin distribution, n-step ahead,
/// and the long-run stationary distribution.
/// </summary>
public class MarkovModel
{
    public const int STATE_COUNT = 3;

    private readonly double[,] _transition;

    public ActivityState CurrentState { get; }
    public double[,] TransitionMatrix => _transition;

    public MarkovModel(double[,] transition, ActivityState currentState)
    {
        _transition = transition;
        CurrentState = currentState;
    }

    public double[] NextStateProbabilities()
    {
        return Forecast(1);
    }

    public double[] Forecast(int steps)
    {
        double[] distribution = new double[STATE_COUNT];
        distribution[(int)CurrentState] = 1.0;

        for (int step = 0; step < steps; step++)
        {
            distribution = Advance(distribution);
        }
        return distribution;
    }

    public double[] StationaryDistribution()
    {
        double[] distribution = { 1.0 / STATE_COUNT, 1.0 / STATE_COUNT, 1.0 / STATE_COUNT };
        for (int iteration = 0; iteration < 200; iteration++)
        {
            distribution = Advance(distribution);
        }
        return distribution;
    }

    private double[] Advance(double[] distribution)
    {
        double[] next = new double[STATE_COUNT];
        for (int to = 0; to < STATE_COUNT; to++)
        {
            double sum = 0.0;
            for (int from = 0; from < STATE_COUNT; from++)
            {
                sum += distribution[from] * _transition[from, to];
            }
            next[to] = sum;
        }
        return next;
    }
}
