/// <summary>
/// Origin catalog of a seismic record. Persisted as the string constants below so the
/// raw SQLite file stays human-readable when inspected for analysis.
/// </summary>
public enum EarthquakeSource
{
    Usgs,
    Emsc
}

public static class EarthquakeSourceNames
{
    public const string USGS = "USGS";
    public const string EMSC = "EMSC";

    public static string ToName(EarthquakeSource source)
    {
        string name;
        switch (source)
        {
            case EarthquakeSource.Usgs:
                name = USGS;
                break;
            case EarthquakeSource.Emsc:
                name = EMSC;
                break;
            default:
                name = source.ToString();
                break;
        }
        return name;
    }
}
