using System.Globalization;
using Seismic.Api.Contracts;
using Seismic.Api.Services;

const string CorsPolicy = "SeismicClient";

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// --- Configuration: database path + grid parameters + CORS origins ---
IConfigurationSection seismic = builder.Configuration.GetSection("Seismic");

SeismicGridConfig gridConfig = new SeismicGridConfig();
seismic.GetSection("Grid").Bind(gridConfig);

string configuredDbPath = seismic.GetValue<string>("DatabasePath") ?? "earthquakes.db";
string databasePath = Path.IsPathRooted(configuredDbPath)
    ? configuredDbPath
    : Path.Combine(builder.Environment.ContentRootPath, configuredDbPath);

string[] corsOrigins = seismic.GetSection("CorsOrigins").Get<string[]>() ?? Array.Empty<string>();

// --- Services ---
builder.Services.AddSingleton(new SeismicAnalysisService(gridConfig, databasePath));

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
    {
        if (corsOrigins.Length == 0)
        {
            // Dev default: any origin (Unity Editor, localhost web viewer, github.io demo).
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod();
        }
    });
});

WebApplication app = builder.Build();
app.UseCors(CorsPolicy);

// Lightweight request log (method, path, status, ms) — makes the client↔server round-trips visible
// during the demo and while verifying the Unity remote backend.
app.Use(async (context, next) =>
{
    long startTicks = Environment.TickCount64;
    await next();
    long ms = Environment.TickCount64 - startTicks;
    ILogger logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Request");
    logger.LogInformation("{Method} {Path}{Query} -> {Status} ({Ms} ms)",
        context.Request.Method, context.Request.Path, context.Request.QueryString, context.Response.StatusCode, ms);
});

SeismicAnalysisService analysis = app.Services.GetRequiredService<SeismicAnalysisService>();
analysis.Initialize();

// --- Endpoints ---
app.MapGet("/api/health", (SeismicAnalysisService svc) =>
{
    long count;
    try
    {
        count = svc.EventCount();
    }
    catch (Exception)
    {
        return Results.Ok(new { status = "db-error", eventsCount = 0L, hazardWarm = false, warmKeys = Array.Empty<string>() });
    }

    string[] warm = svc.WarmKeys().ToArray();
    return Results.Ok(new
    {
        status = "ok",
        eventsCount = count,
        hazardWarm = warm.Length > 0,
        warmKeys = warm
    });
});

app.MapGet("/api/hazard", (double target, double horizon, SeismicAnalysisService svc) =>
{
    if (target <= 0 || horizon <= 0)
    {
        return Results.BadRequest(new { error = "target and horizon must be positive." });
    }
    return Results.Ok(svc.GetHazard(target, horizon));
});

app.MapGet("/api/cell", (double lat, double lon, double target, double horizon, SeismicAnalysisService svc) =>
{
    if (target <= 0 || horizon <= 0)
    {
        return Results.BadRequest(new { error = "target and horizon must be positive." });
    }
    return Results.Ok(svc.GetCell(lat, lon, target, horizon));
});

app.MapPost("/api/backtest", (BacktestRequest body, SeismicAnalysisService svc) =>
{
    if (body.Target <= 0 || body.SplitYear < 1900 || body.SplitYear > 2100)
    {
        return Results.BadRequest(new { error = "target must be positive and splitYear in [1900, 2100]." });
    }
    return Results.Ok(svc.RunBacktest(body.Target, body.SplitYear));
});

app.MapGet("/api/events", (SeismicAnalysisService svc,
    double? minMag, string? from, string? to, string? bbox,
    double? minDepth, double? maxDepth, string? source, int? limit) =>
{
    double minMagnitude = minMag ?? 4.5;
    int cap = limit ?? int.MaxValue; // no cap unless the client asks for one

    long? fromMs = null;
    if (!string.IsNullOrEmpty(from))
    {
        if (!EarthquakeTimeUtil.TryParseIso8601(from, out long parsed))
        {
            return Results.BadRequest(new { error = "from must be an ISO-8601 UTC timestamp." });
        }
        fromMs = parsed;
    }

    long? toMs = null;
    if (!string.IsNullOrEmpty(to))
    {
        if (!EarthquakeTimeUtil.TryParseIso8601(to, out long parsed))
        {
            return Results.BadRequest(new { error = "to must be an ISO-8601 UTC timestamp." });
        }
        toMs = parsed;
    }

    // bbox = minLon,minLat,maxLon,maxLat
    double? minLon = null, minLat = null, maxLon = null, maxLat = null;
    if (!string.IsNullOrEmpty(bbox))
    {
        string[] parts = bbox.Split(',');
        if (parts.Length != 4 ||
            !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double a) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double b) ||
            !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double c) ||
            !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
        {
            return Results.BadRequest(new { error = "bbox must be 'minLon,minLat,maxLon,maxLat'." });
        }
        minLon = a; minLat = b; maxLon = c; maxLat = d;
    }

    return Results.Ok(svc.GetEvents(fromMs, toMs, minMagnitude, minLat, maxLat, minLon, maxLon, minDepth, maxDepth, source, cap));
});

// --- Optional cache warm-up so the first client request is fast ---
if (seismic.GetValue("WarmOnStartup", true))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(() =>
        {
            ILogger logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Warmup");
            try
            {
                double target = gridConfig.ForecastTargetMagnitude;
                double horizon = gridConfig.ForecastHorizonYears;
                logger.LogInformation("Warming hazard cache for target=M{Target} horizon={Horizon}y…", target, horizon);
                var response = analysis.GetHazard(target, horizon);
                logger.LogInformation("Hazard cache warm: {Cells} cells in {Ms} ms.", response.Cells.Count, response.Meta.ComputedMs);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Hazard warm-up failed.");
            }
        });
    });
}

app.Run();
