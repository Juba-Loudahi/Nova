using System.Diagnostics;
using Nova.DI.Comparison;

namespace Nova.DI.Dashboard.Services;

public sealed class RunCoordinator
{
    private readonly ReportStore _store;
    private readonly ILogger<RunCoordinator> _logger;
    private readonly Lock _sync = new();
    private RunStatus _status = new("Idle", "-", "Waiting", 0, 0, null, null, null);

    public RunCoordinator(ReportStore store, ILogger<RunCoordinator> logger)
    {
        _store = store;
        _logger = logger;
    }

    public RunStatus Status => Volatile.Read(ref _status);

    public static DashboardReport Execute(string profile, Action<string, int, int>? progress = null)
    {
        var settings = profile == "full" ? RunSettings.Full : RunSettings.Quick;
        var watch = Stopwatch.StartNew();
        var total = PerformanceCatalog.All.Count + 5 + SafetyCatalog.All.Count;
        var done = 0;
        var performance = ComparisonRunner.RunPerformance(settings, progress: title => progress?.Invoke($"Measuring: {title}", done++, total));
        var cold = ComparisonRunner.RunColdStart(settings, name => progress?.Invoke($"Cold start: {name}", done++, total));
        var safety = new List<SafetyResult>();
        foreach (var scenario in SafetyCatalog.All)
        {
            progress?.Invoke($"Safety: {scenario.Title}", done++, total);
            safety.AddRange(ComparisonRunner.RunSafety(ProbeRunner.RunIsolated, [scenario]));
        }

        progress?.Invoke("Done", total, total);
        return new DashboardReport(profile, Math.Round(watch.Elapsed.TotalSeconds, 1), ComparisonRunner.Environment(), performance, cold, safety);
    }

    public bool TryStart(string profile)
    {
        lock (_sync)
        {
            if (Status.State == "Running")
            {
                return false;
            }

            Volatile.Write(ref _status, new RunStatus("Running", profile, "Starting", 0, 1, DateTimeOffset.Now, null, null));
        }

        var thread = new Thread(() => Run(profile))
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest,
            Name = "Nova.DI benchmark runner",
        };
        thread.Start();
        return true;
    }

    private void Run(string profile)
    {
        var started = Status.StartedAt;
        try
        {
            var report = Execute(profile, (step, completed, total) =>
                Volatile.Write(ref _status, new RunStatus("Running", profile, step, completed, total, started, null, null)));
            _store.Save(report);
            Volatile.Write(ref _status, new RunStatus("Completed", profile, "Done", 1, 1, started, DateTimeOffset.Now, null));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Benchmark run failed");
            Volatile.Write(ref _status, new RunStatus("Failed", profile, "Failed", 0, 1, started, DateTimeOffset.Now, exception.Message));
        }
    }
}
