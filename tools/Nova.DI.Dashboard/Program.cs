using Nova.DI.Dashboard.Services;
using Nova.DI.Interop;

if (args.Contains(ProbeRunner.ProbeArgument))
{
    return ProbeRunner.RunProbe(args);
}

if (args.Contains("--export"))
{
    return HtmlExporter.RunExport(args);
}

var builder = WebApplication.CreateBuilder(args);
builder.UseNovaDI();
builder.Services.AddSingleton<RepositoryLocator>();
builder.Services.AddSingleton<ReportStore>();
builder.Services.AddSingleton<RunCoordinator>();
builder.Services.AddSingleton<XRayService>();
builder.Services.AddSingleton<ResultImporters>();
builder.Services.AddSingleton<SnapshotBuilder>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals;
});

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/snapshot", (SnapshotBuilder snapshots, IServiceProvider services) =>
{
    var container = services.GetNovaContainer();
    var live = container is null
        ? null
        : XRayService.Describe(
            "Ce tableau de bord",
            "Le container réel de cette application ASP.NET Core : Nova.DI héberge tous les services du framework (routage, logs, options, fichiers statiques...).",
            container,
            null,
            withGraph: false);
    return Results.Ok(snapshots.Build(live, embedded: false));
});

app.MapGet("/api/runs/current", (RunCoordinator runs) => runs.Status);

app.MapPost("/api/runs", (string? profile, RunCoordinator runs) =>
{
    var selected = profile == "full" ? "full" : "quick";
    return runs.TryStart(selected) ? Results.Accepted("/api/runs/current", runs.Status) : Results.Conflict(runs.Status);
});

app.MapGet("/api/export", (SnapshotBuilder snapshots, RepositoryLocator locator) =>
{
    var html = HtmlExporter.Render(HtmlExporter.FindWebRoot(locator), snapshots.Build(null, embedded: true));
    return Results.File(System.Text.Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8", "nova-di-dashboard.html");
});

app.Run();
return 0;
