using MineReports;

// A published folder has wwwroot beside the executable, so that folder is the content root
// even if the process was started somewhere else. `dotnet run` does not copy wwwroot into
// bin/, and without a launch profile the environment is Production, so the static-asset
// manifest is not used. In that case keep the current directory (the project folder).
var besideExecutable = AppContext.BaseDirectory;
var contentRoot = Directory.Exists(Path.Combine(besideExecutable, "wwwroot"))
    ? besideExecutable
    : Directory.GetCurrentDirectory();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals;
});
var maxTitles = builder.Configuration.GetValue("Mining:MaxTitles", 20000);
builder.Services.AddSingleton(sp =>
{
    var environment = sp.GetRequiredService<IWebHostEnvironment>();
    var storePath = builder.Configuration.GetValue<string>("Store:Path");
    return new BackgroundMinerSession(FindData(environment, "keto-cta-quant-and-semi-quant.csv"), FindData(environment, "keto-cta-qangio.csv"), maxTitles, storePath);
});
builder.Services.AddHostedService<MinerHost>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/presets", (BackgroundMinerSession miner) => Results.Ok(new { presets = miner.PresetSummaries() }));

app.MapGet("/api/presets/{name}", (string name, BackgroundMinerSession miner) =>
{
    try
    {
        var titles = miner.PresetTitles(name);
        return Results.Ok(new { name, count = titles.Length, titles });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/titles", (TitleBody body, BackgroundMinerSession miner) =>
{
    try
    {
        var accepted = miner.Enqueue(body.Titles ?? []);
        return Results.Ok(new { accepted, status = miner.Status() });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/miner/start", (StartBody? body, BackgroundMinerSession miner) =>
{
    try
    {
        var save = body?.Save ?? false;
        if (save && string.IsNullOrWhiteSpace(body?.Purpose))
            return Results.BadRequest(new { error = "A purpose is required when a run is saved to the mining store." });
        if (save && miner.IsRunning)
            miner.Stop();
        var already = miner.IsRunning;
        miner.Start(body?.Purpose, save);
        return Results.Ok(new { alreadyRunning = already, status = miner.Status() });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/runs", (BackgroundMinerSession miner) => Results.Ok(miner.Runs()));

app.MapGet("/api/runs/{id}/fits", (string id, BackgroundMinerSession miner) => Results.Ok(miner.RecomputedFitsForRun(id)));

app.MapGet("/api/fits", (string title, BackgroundMinerSession miner) =>
{
    try
    {
        return Results.Ok(miner.FitsForTitle(title));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/miner/stop", (BackgroundMinerSession miner) =>
{
    miner.Stop();
    return Results.Ok(miner.Status());
});

app.MapPost("/api/miner/clear", (BackgroundMinerSession miner) =>
{
    miner.Clear();
    return Results.Ok(miner.Status());
});

app.MapGet("/api/miner/status", (BackgroundMinerSession miner) => Results.Ok(miner.Status()));

app.MapGet("/api/offset-report", (string title, string set, string? axis, double? min, double? max, BackgroundMinerSession miner) =>
{
    try
    {
        return Results.Ok(miner.OffsetReport(title, set, axis, min, max));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/scatter", (string title, string set, double? level, string? axes, string? compactTicks, BackgroundMinerSession miner) =>
{
    try
    {
        return Results.Ok(miner.Scatter(title, set, level ?? 0.95, LogView.Requested(axes), LogView.CompactTicks(compactTicks)));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/scatter/slopes", (
    string title,
    string set,
    string? title2,
    string? set2,
    string? title3,
    string? set3,
    double? level,
    BackgroundMinerSession miner) =>
{
    try
    {
        var series = new List<(string Title, string Set)> { (title, set) };
        if (!string.IsNullOrWhiteSpace(title2) || !string.IsNullOrWhiteSpace(set2))
            series.Add((title2 ?? "", set2 ?? ""));
        if (!string.IsNullOrWhiteSpace(title3) || !string.IsNullOrWhiteSpace(set3))
            series.Add((title3 ?? "", set3 ?? ""));
        return Results.Ok(miner.ScatterSlopes(series, level ?? 0.95));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/stacked", (HttpRequest request, BackgroundMinerSession miner) =>
{
    try
    {
        var query = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in request.Query)
            query[item.Key] = item.Value.Count > 0 ? item.Value[0] : "";
        return Results.Content(miner.Stacked(query), "application/json");
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/dusts", (DustQueryBody body, BackgroundMinerSession miner) =>
    Results.Ok(miner.Query(body.Search, body.Limit, body.MaxP, body.Sets)));

app.Run();

static string FindData(IWebHostEnvironment environment, string fileName)
{
    var candidates = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "Data", fileName),
        Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "KetoCtaRegressions", "TestData", fileName))
    };
    return candidates.FirstOrDefault(File.Exists)
        ?? throw new FileNotFoundException($"Dataset file '{fileName}' was not next to the app or in KetoCtaRegressions/TestData.");
}

public sealed class MinerHost(BackgroundMinerSession session) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        session.Start();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        session.Stop();
        return Task.CompletedTask;
    }
}

public sealed record TitleBody(string[]? Titles);

public sealed record StartBody(string? Purpose, bool Save);

public sealed record DustQueryBody(string? Search, int Limit, double? MaxP, string[]? Sets);
