using System.Text.Json;

namespace Nova.DI.Dashboard.Services;

public sealed class ReportStore
{
    private readonly RepositoryLocator _locator;
    private DashboardReport? _latest;

    public ReportStore(RepositoryLocator locator)
    {
        _locator = locator;
        _latest = Load();
    }

    public DashboardReport? Latest => Volatile.Read(ref _latest);

    public void Save(DashboardReport report)
    {
        Volatile.Write(ref _latest, report);
        Directory.CreateDirectory(_locator.ArtifactsDirectory);
        File.WriteAllText(_locator.LatestReportPath, JsonSerializer.Serialize(report, JsonDefaults.Indented));
    }

    private DashboardReport? Load()
    {
        if (!File.Exists(_locator.LatestReportPath))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<DashboardReport>(File.ReadAllText(_locator.LatestReportPath), JsonDefaults.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
