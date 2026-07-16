using System;

/// <summary>
/// Great-circle distance between two geographic points. Used by the deduplicator to decide
/// whether two catalog entries describe the same epicentre.
/// </summary>
public static class GeoDistance
{
    private const double EARTH_RADIUS_KM = 6371.0;

    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = ToRadians(lat2 - lat1);
        double dLon = ToRadians(lon2 - lon1);

        double sinLat = Math.Sin(dLat * 0.5);
        double sinLon = Math.Sin(dLon * 0.5);

        double a = sinLat * sinLat
                   + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) * sinLon * sinLon;
        double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));

        return EARTH_RADIUS_KM * c;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }
}
