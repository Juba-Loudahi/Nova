namespace Nova.DI.Dashboard.Services;

public sealed record DashboardSnapshot(
    DashboardReport? Report,
    IReadOnlyList<ContainerXRay> XRay,
    ContainerXRay? Live,
    IReadOnlyList<FeatureRow> Features,
    IReadOnlyList<TestProjectSummary> Tests,
    IReadOnlyList<BenchmarkDotNetReport> BenchmarkDotNet,
    bool Embedded);

public sealed class SnapshotBuilder
{
    private readonly ReportStore _store;
    private readonly XRayService _xray;
    private readonly ResultImporters _importers;

    public SnapshotBuilder(ReportStore store, XRayService xray, ResultImporters importers)
    {
        _store = store;
        _xray = xray;
        _importers = importers;
    }

    public DashboardSnapshot Build(ContainerXRay? live, bool embedded)
        => new(
            _store.Latest,
            _xray.Samples(),
            live,
            FeatureMatrix.Rows,
            _importers.TestResults(),
            _importers.BenchmarkDotNet(),
            embedded);
}
