using Nova.DI.Comparison;

namespace Nova.DI.Dashboard.Services;

public sealed record DashboardReport(
    string Profile,
    double DurationSeconds,
    EnvironmentInfo Environment,
    IReadOnlyList<PerformanceScenarioResult> Performance,
    IReadOnlyList<ColdStartResult> ColdStart,
    IReadOnlyList<SafetyResult> Safety);

public sealed record RunStatus(
    string State,
    string Profile,
    string Step,
    int Completed,
    int Total,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string? Error);

public sealed record FeatureRow(string Area, string Feature, string Microsoft, string Nova, bool Advantage);

public sealed record TestProjectSummary(string Project, int Total, int Passed, int Failed, int Skipped, double DurationSeconds, DateTimeOffset RunAt, IReadOnlyList<TestGroup> Groups);

public sealed record TestGroup(string Name, int Total, int Passed);

public sealed record BenchmarkDotNetRow(string Suite, string Method, string Parameters, double MeanNs, double MedianNs, double StdDevNs, double? AllocatedBytes);

public sealed record BenchmarkDotNetReport(string Source, DateTimeOffset GeneratedAt, string? Runtime, IReadOnlyList<BenchmarkDotNetRow> Rows);

public sealed record ContainerXRay(
    string Name,
    string Description,
    ContainerStatistics Statistics,
    IReadOnlyDictionary<string, int> Lifetimes,
    IReadOnlyList<DiagnosticFinding> Findings,
    string? Mermaid,
    DependencyNode? Tree,
    IReadOnlyList<string> Registrations);
