using System.Reflection;
using System.Runtime.InteropServices;
using Nova.DI.Comparison.Domain;
using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Comparison;

public sealed record EnvironmentInfo(
    string Runtime,
    string OperatingSystem,
    string Architecture,
    int ProcessorCount,
    bool IsOptimized,
    string NovaVersion,
    string MicrosoftVersion,
    DateTimeOffset GeneratedAt);

public sealed record PerformanceResult(
    string Contender,
    string Family,
    double MedianNs,
    double MinNs,
    double MeanNs,
    double StdDevNs,
    double AllocatedBytes,
    double RatioToMicrosoft);

public sealed record PerformanceScenarioResult(
    string Id,
    string Title,
    string Description,
    int Nodes,
    string Operation,
    double? ManualNs,
    double? ManualBytes,
    IReadOnlyList<PerformanceResult> Results);

public sealed record ColdStartResult(
    string Contender,
    string Family,
    bool Validates,
    int Registrations,
    double BuildMs,
    double BuildAndFirstResolveMs,
    double SecondResolveUs);

public sealed record SafetyCell(
    string Contender,
    string Family,
    OutcomeKind Kind,
    string Summary,
    string? ExceptionType,
    string? Message,
    double? Metric);

public sealed record SafetyResult(
    string Id,
    string Title,
    string Category,
    string Description,
    string Impact,
    string? MetricLabel,
    IReadOnlyList<SafetyCell> Cells);

public sealed record RunSettings(int Samples = 21, double BatchMilliseconds = 2, double WarmupMilliseconds = 120, int ColdRuns = 15, int ColdRegistrations = 500)
{
    public static RunSettings Quick { get; } = new(11, 1, 60, 7, 300);

    public static RunSettings Full { get; } = new();
}

public static class ComparisonRunner
{
    public static EnvironmentInfo Environment()
        => new(
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription,
            RuntimeInformation.ProcessArchitecture.ToString(),
            System.Environment.ProcessorCount,
            IsOptimized(),
            VersionOf(typeof(ServiceProvider).Assembly),
            VersionOf(typeof(Ms.ServiceProvider).Assembly),
            DateTimeOffset.Now);

    public static IReadOnlyList<PerformanceScenarioResult> RunPerformance(RunSettings settings, IEnumerable<PerformanceScenario>? scenarios = null, IEnumerable<Contender>? contenders = null, Action<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var selectedContenders = (contenders ?? Contender.Performance).ToArray();
        var results = new List<PerformanceScenarioResult>();
        foreach (var scenario in scenarios ?? PerformanceCatalog.All)
        {
            progress?.Invoke(scenario.Title);
            var owned = new List<IDisposable>();
            var operations = new List<Func<object?>>();
            Measurement[] measurements;
            try
            {
                foreach (var contender in selectedContenders)
                {
                    var container = contender.Build(scenario.Registrations);
                    owned.Add(container.Owner);
                    operations.Add(scenario.CreateOperation(container, out var state));
                    if (state is not null)
                    {
                        owned.Insert(0, state);
                    }
                }

                if (scenario.Manual is not null)
                {
                    operations.Add(scenario.Manual);
                }

                measurements = MicroHarness.MeasureInterleaved(operations, settings.Samples, settings.BatchMilliseconds, settings.WarmupMilliseconds);
            }
            finally
            {
                foreach (var disposable in owned)
                {
                    disposable.Dispose();
                }
            }

            Measurement? manual = scenario.Manual is null ? null : measurements[^1];
            var measured = selectedContenders.Select((contender, index) => (Contender: contender, Measurement: measurements[index])).ToList();

            var baseline = measured.FirstOrDefault(m => m.Contender.Kind == ContenderKind.Microsoft).Measurement?.MedianNs ?? double.NaN;
            results.Add(new PerformanceScenarioResult(
                scenario.Id,
                scenario.Title,
                scenario.Description,
                scenario.Nodes,
                scenario.Operation.ToString(),
                manual?.MedianNs,
                manual?.AllocatedBytes,
                [.. measured.Select(m => new PerformanceResult(
                    m.Contender.Name,
                    m.Contender.Family,
                    m.Measurement.MedianNs,
                    m.Measurement.MinNs,
                    m.Measurement.MeanNs,
                    m.Measurement.StdDevNs,
                    m.Measurement.AllocatedBytes,
                    Math.Round(m.Measurement.MedianNs / baseline, 3)))]));
        }

        return results;
    }

    public static IReadOnlyList<ColdStartResult> RunColdStart(RunSettings settings, Action<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var registrations = PerformanceCatalog.ColdStart(settings.ColdRegistrations);
        var results = new List<ColdStartResult>();
        var contenders = new[] { Contender.Microsoft, Contender.MicrosoftValidated, Contender.NovaRuntime, Contender.NovaCompiled, Contender.NovaDynamic };
        foreach (var contender in contenders)
        {
            progress?.Invoke(contender.Name);
            var build = MicroHarness.MeasureCold(() => contender.Build(registrations).Owner.Dispose(), settings.ColdRuns);
            var first = MicroHarness.MeasureCold(
                () =>
                {
                    var container = contender.Build(registrations);
                    container.Resolve(typeof(IEnumerable<IColdService>));
                    container.Owner.Dispose();
                },
                settings.ColdRuns);
            var warm = contender.Build(registrations);
            warm.Resolve(typeof(IEnumerable<IColdService>));
            warm.Resolve(typeof(IEnumerable<IColdService>));
            Thread.Sleep(20);
            var second = MicroHarness.MeasureCold(() => warm.Resolve(typeof(IEnumerable<IColdService>)), settings.ColdRuns * 4);
            warm.Owner.Dispose();
            results.Add(new ColdStartResult(
                contender.Name,
                contender.Family,
                contender.Kind != ContenderKind.Microsoft,
                settings.ColdRegistrations,
                Math.Round(build.MedianMs, 3),
                Math.Round(first.MedianMs, 3),
                Math.Round(second.MedianMs * 1000, 2)));
        }

        return results;
    }

    public static IReadOnlyList<SafetyResult> RunSafety(Func<SafetyScenario, Contender, ScenarioOutcome>? isolated = null, IEnumerable<SafetyScenario>? scenarios = null)
    {
        var results = new List<SafetyResult>();
        foreach (var scenario in scenarios ?? SafetyCatalog.All)
        {
            var cells = new List<SafetyCell>();
            foreach (var contender in Contender.Safety)
            {
                var outcome = scenario.RequiresIsolatedProcess
                    ? isolated?.Invoke(scenario, contender) ?? new ScenarioOutcome(OutcomeKind.NotSupported, "Nécessite un processus isolé.")
                    : scenario.Run(contender);
                cells.Add(new SafetyCell(contender.Name, contender.Family, outcome.Kind, outcome.Summary, outcome.ExceptionType, outcome.Message, outcome.Metric));
            }

            results.Add(new SafetyResult(scenario.Id, scenario.Title, scenario.Category, scenario.Description, scenario.Impact, scenario.MetricLabel, cells));
        }

        return results;
    }

    public static Contender ContenderByKind(ContenderKind kind) => kind switch
    {
        ContenderKind.Microsoft => Contender.Microsoft,
        ContenderKind.MicrosoftValidated => Contender.MicrosoftValidated,
        ContenderKind.NovaRuntime => Contender.NovaRuntime,
        ContenderKind.NovaCompiled => Contender.NovaCompiled,
        ContenderKind.NovaStrict => Contender.NovaStrict,
        _ => Contender.NovaDynamic,
    };

    private static bool IsOptimized()
    {
        var attribute = typeof(ServiceProvider).Assembly.GetCustomAttribute<System.Diagnostics.DebuggableAttribute>();
        return attribute is null || !attribute.IsJITOptimizerDisabled;
    }

    private static string VersionOf(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (informational is not null)
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus > 0 ? informational[..plus] : informational;
        }

        return assembly.GetName().Version?.ToString() ?? "?";
    }
}
