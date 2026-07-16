using System;
using System.Globalization;

/// <summary>
/// Conversions between the unified Unix-millisecond UTC storage format and the
/// representations the two catalogs use (USGS: epoch ms; EMSC: ISO-8601 strings).
/// </summary>
public static class EarthquakeTimeUtil
{
    private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static long ToUnixMs(DateTime time)
    {
        return (long)(time.ToUniversalTime() - Epoch).TotalMilliseconds;
    }

    public static DateTime FromUnixMs(long unixMs)
    {
        return Epoch.AddMilliseconds(unixMs);
    }

    public static bool TryParseIso8601(string value, out long unixMs)
    {
        unixMs = 0;

        bool parsed = false;
        if (!string.IsNullOrEmpty(value))
        {
            if (DateTime.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out DateTime time))
            {
                unixMs = ToUnixMs(time);
                parsed = true;
            }
        }

        return parsed;
    }

    /// <summary>FDSN web services accept ISO-8601 without a trailing zone marker (treated as UTC).</summary>
    public static string ToFdsnDate(DateTime time)
    {
        return time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    }
}
