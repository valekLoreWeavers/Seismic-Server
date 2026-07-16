namespace Seismic.Api.Contracts;

/// <summary>One epicentre for the Events layer — the only fields the globe renderer needs.</summary>
public sealed record EventPointDto(double Lat, double Lon, double Mag, long Time, double Depth);

/// <summary>Provenance of a decimated event selection.</summary>
public sealed record EventsMetaDto(long Matched, int Returned, bool Capped, double MinMagApplied);

/// <summary>
/// Response of <c>GET /api/events</c> — server-decimated epicentres. Major events (≥ the major
/// threshold) are always included; the remainder is a systematic time-ordered sample, hard-capped.
/// </summary>
public sealed record EventsResponse(EventsMetaDto Meta, IReadOnlyList<EventPointDto> Events);
