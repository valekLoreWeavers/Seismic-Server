namespace Seismic.Api.Contracts;

/// <summary>Grid cell indices (south-pole / antimeridian origin), echoed back for the client.</summary>
public sealed record CellKeyDto(int LatIndex, int LonIndex);

/// <summary>Hazard fields for one cell (same numbers as the hazard map).</summary>
public sealed record CellHazardDto(double B, double Rate, double P, double Ret, bool Valid);

/// <summary>Fitted 3-state Markov chain for a cell: current state + row-stochastic 3×3 matrix.</summary>
public sealed record MarkovDto(int State, string StateName, double[][] Matrix);

/// <summary>
/// Response of <c>GET /api/cell</c> — the server-side equivalent of the Unity region panel
/// (<c>RegionAnalysis</c>). <c>Hazard</c>/<c>Markov</c> are null when the cell has no time series.
/// </summary>
public sealed record CellResponse(
    double Lat,
    double Lon,
    CellKeyDto Cell,
    int EventCount,
    CellHazardDto? Hazard,
    MarkovDto? Markov);
