namespace Nova.DI;

public enum FindingSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}

public sealed record DiagnosticFinding(FindingSeverity Severity, string Code, string Service, string Message);

public sealed record DependencyNode(
    string Service,
    string? Implementation,
    string Lifetime,
    string Kind,
    string? Key,
    IReadOnlyList<DependencyNode> Dependencies)
{
    public int Count => 1 + Dependencies.Sum(d => d.Count);

    public int Depth => 1 + (Dependencies.Count == 0 ? 0 : Dependencies.Max(d => d.Depth));
}

public sealed record ContainerStatistics(
    int Registrations,
    int PlannedCallSites,
    int ResolvedServiceTypes,
    int CompiledServiceTypes,
    long ScopesCreated,
    long ScopesDisposed,
    int RootCachedInstances,
    int RootTrackedDisposables,
    long RootDisposableTransients,
    ResolverMode Mode,
    TimeSpan BuildDuration);

public static class FindingCodes
{
    public const string MissingDependency = "NOVA001";
    public const string CircularDependency = "NOVA002";
    public const string CaptiveDependency = "NOVA003";
    public const string ConstructorSelection = "NOVA004";
    public const string TransientCapturedBySingleton = "NOVA005";
    public const string DisposableTransient = "NOVA006";
    public const string ShadowedRegistration = "NOVA007";
    public const string AsyncOnlyDisposable = "NOVA008";
    public const string RootDisposableTransient = "NOVA009";
    public const string FactoryRegistration = "NOVA010";
}
