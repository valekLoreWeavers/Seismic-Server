namespace Seismic.Api.Contracts;

/// <summary>One reliability-diagram bin: mean forecast probability vs observed frequency.</summary>
public sealed record ReliabilityBinDto(double Predicted, double Observed, int Count);

/// <summary>Request body of <c>POST /api/backtest</c>.</summary>
public sealed record BacktestRequest(double Target, int SplitYear);

/// <summary>
/// Response of <c>POST /api/backtest</c> — mirrors <c>BacktestResult</c>. Per-cell <c>Outcomes</c>
/// are intentionally omitted (the reliability diagram doesn't use them).
/// </summary>
public sealed record BacktestResponse(
    double Brier,
    double Skill,
    int Cells,
    double BaseRate,
    IReadOnlyList<ReliabilityBinDto> Reliability);
