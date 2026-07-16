namespace Seismic.Api.Contracts;

/// <summary>Wire form of one <c>CellHazardResult</c> for the hazard-map layer.</summary>
public sealed record HazardCellDto(
    int LatIndex,
    int LonIndex,
    double Lat,
    double Lon,
    double B,
    double Rate,
    double P,
    double Ret,
    bool Valid);

/// <summary>Descriptive header for a hazard computation (parameters + provenance, not science input).</summary>
public sealed record HazardMetaDto(
    double Target,
    double Horizon,
    double CellSize,
    double Completeness,
    bool Declustering,
    double CatalogYears,
    int CellCount,
    long ComputedMs,
    bool Cached);

/// <summary>Response of <c>GET /api/hazard</c> — mirrors <c>SeismicHazardService.ComputeAll</c>.</summary>
public sealed record HazardResponse(HazardMetaDto Meta, IReadOnlyList<HazardCellDto> Cells);
