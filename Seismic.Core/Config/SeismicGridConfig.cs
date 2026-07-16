/// <summary>
/// Plain (non-Unity) counterpart of the Unity <c>SeismicGridConfig</c> ScriptableObject. Property
/// names, types and default values are kept identical to the ScriptableObject so the analytical
/// services — copied verbatim from the Unity project — compile and behave unchanged. On the server
/// this is populated from <c>appsettings.json</c>; the science reads it exactly as before.
/// </summary>
public class SeismicGridConfig
{
    public float CellSizeDegrees { get; set; } = 5f;
    public int BinDurationDays { get; set; } = 365;
    public float AnalysisMinMagnitude { get; set; } = 2.5f;

    public float CompletenessMagnitude { get; set; } = 4.5f;
    public float ForecastTargetMagnitude { get; set; } = 6.0f;
    public float ForecastHorizonYears { get; set; } = 10f;

    public bool EnableDeclustering { get; set; } = true;
    public float DeclusterWindowScale { get; set; } = 1f;

    public int MinReliableEvents { get; set; } = 15;
    public float BValueMin { get; set; } = 0.7f;
    public float BValueMax { get; set; } = 1.3f;

    public int BacktestSplitYear { get; set; } = 2015;
}
