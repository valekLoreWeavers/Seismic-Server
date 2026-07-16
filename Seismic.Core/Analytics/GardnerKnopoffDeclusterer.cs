using System;
using System.Collections.Generic;

/// <summary>
/// Gardner–Knopoff (1974) window declustering: flags aftershocks (and coincident cross-source
/// duplicates) so that clustered sequences don't inflate the Gutenberg–Richter rate, which is what
/// makes the Poisson forecast over-estimate hazard in recently-ruptured zones. Each event opens a
/// space–time window; smaller later events inside it are marked as aftershocks, and an event that
/// falls inside a <em>larger</em> later event's reach is itself demoted to a foreshock. Only the
/// surviving mainshocks feed the hazard fit.
///
/// Window sizes use the standard GK74 fit (see van Stiphout, Zhuang &amp; Marsan, 2012, CORSSA):
///   L(M) = 10^(0.1238·M + 0.983) km
///   T(M) = 10^(0.032·M + 2.7389) days,  M ≥ 6.5
///        = 10^(0.5409·M − 0.547) days,  M &lt; 6.5
/// </summary>
public class GardnerKnopoffDeclusterer
{
    private const double EARTH_RADIUS_KM = 6371.0;
    private const double MS_PER_DAY = 86400000.0;
    private const double DEG_TO_RAD = Math.PI / 180.0;

    private const double DISTANCE_SLOPE = 0.1238;
    private const double DISTANCE_INTERCEPT = 0.983;
    private const double TIME_LARGE_SLOPE = 0.032;
    private const double TIME_LARGE_INTERCEPT = 2.7389;
    private const double TIME_SMALL_SLOPE = 0.5409;
    private const double TIME_SMALL_INTERCEPT = -0.547;
    private const double LARGE_MAGNITUDE_THRESHOLD = 6.5;

    /// <summary>
    /// Marks each event as a mainshock (true) or aftershock/foreshock/duplicate (false). Input must be
    /// sorted by origin time ascending; the returned array is index-aligned with it.
    /// </summary>
    public bool[] MarkMainshocks(IReadOnlyList<HazardEventRow> eventsByTimeAsc, double windowScale)
    {
        int count = eventsByTimeAsc != null ? eventsByTimeAsc.Count : 0;
        bool[] isMainshock = new bool[count];

        if (count > 0)
        {
            double scale = windowScale > 0.0 ? windowScale : 1.0;

            long[] time = new long[count];
            double[] lat = new double[count];
            double[] lon = new double[count];
            double[] mag = new double[count];
            bool[] removed = new bool[count];
            for (int i = 0; i < count; i++)
            {
                HazardEventRow row = eventsByTimeAsc[i];
                time[i] = row.OriginTimeUnixMs;
                lat[i] = row.Latitude;
                lon[i] = row.Longitude;
                mag[i] = row.Magnitude;
            }

            for (int i = 0; i < count; i++)
            {
                if (!removed[i])
                {
                    double windowKm = SpatialWindowKm(mag[i]) * scale;
                    long windowMs = (long)(TemporalWindowDays(mag[i]) * scale * MS_PER_DAY);

                    for (int j = i + 1; j < count && (time[j] - time[i]) <= windowMs; j++)
                    {
                        if (!removed[j] && DistanceKm(lat[i], lon[i], lat[j], lon[j]) <= windowKm)
                        {
                            if (mag[j] <= mag[i])
                            {
                                removed[j] = true;
                            }
                            else
                            {
                                // A larger event later in the window: demote i to a foreshock of j.
                                removed[i] = true;
                                break;
                            }
                        }
                    }
                }

                isMainshock[i] = !removed[i];
            }
        }

        return isMainshock;
    }

    private static double SpatialWindowKm(double magnitude)
    {
        return Math.Pow(10.0, DISTANCE_SLOPE * magnitude + DISTANCE_INTERCEPT);
    }

    private static double TemporalWindowDays(double magnitude)
    {
        return magnitude >= LARGE_MAGNITUDE_THRESHOLD
            ? Math.Pow(10.0, TIME_LARGE_SLOPE * magnitude + TIME_LARGE_INTERCEPT)
            : Math.Pow(10.0, TIME_SMALL_SLOPE * magnitude + TIME_SMALL_INTERCEPT);
    }

    private static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = (lat2 - lat1) * DEG_TO_RAD;
        double dLon = (lon2 - lon1) * DEG_TO_RAD;
        double sinLat = Math.Sin(dLat * 0.5);
        double sinLon = Math.Sin(dLon * 0.5);
        double a = sinLat * sinLat +
                   Math.Cos(lat1 * DEG_TO_RAD) * Math.Cos(lat2 * DEG_TO_RAD) * sinLon * sinLon;
        return 2.0 * EARTH_RADIUS_KM * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }
}
