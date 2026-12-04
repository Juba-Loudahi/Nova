using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;

namespace Nova.DI.Dashboard.Services;

public sealed class ResultImporters
{
    private readonly RepositoryLocator _locator;

    public ResultImporters(RepositoryLocator locator)
    {
        _locator = locator;
    }

    public IReadOnlyList<TestProjectSummary> TestResults()
    {
        var testsDirectory = Path.Combine(_locator.Root, "tests");
        if (!Directory.Exists(testsDirectory))
        {
            return [];
        }

        return Directory.EnumerateFiles(testsDirectory, "*.trx", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .GroupBy(file => ProjectOf(file.FullName))
            .Select(group => ParseTrx(group.Key, group.OrderByDescending(f => f.LastWriteTimeUtc).First()))
            .Where(summary => summary is not null)
            .Select(summary => summary!)
            .OrderBy(summary => summary.Project, StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<BenchmarkDotNetReport> BenchmarkDotNet()
    {
        var reports = new List<BenchmarkDotNetReport>();
        foreach (var directory in new[] { _locator.Root, Path.Combine(_locator.Root, "benchmarks", "Nova.DI.Benchmarks") })
        {
            var results = Path.Combine(directory, "BenchmarkDotNet.Artifacts", "results");
            if (!Directory.Exists(results))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(results, "*-report-full*.json"))
            {
                var report = ParseBenchmarkDotNet(file);
                if (report is not null)
                {
                    reports.Add(report);
                }
            }
        }

        return [.. reports.OrderByDescending(r => r.GeneratedAt)];
    }

    private static string ProjectOf(string path)
    {
        var parts = path.Split(Path.DirectorySeparatorChar);
        var index = Array.IndexOf(parts, "tests");
        return index >= 0 && index + 1 < parts.Length ? parts[index + 1] : "tests";
    }

    private static TestProjectSummary? ParseTrx(string project, FileInfo file)
    {
        try
        {
            var document = XDocument.Load(file.FullName);
            XNamespace ns = document.Root!.Name.Namespace;
            var results = document.Descendants(ns + "UnitTestResult").ToArray();
            var counters = document.Descendants(ns + "Counters").FirstOrDefault();
            var times = document.Descendants(ns + "Times").FirstOrDefault();
            var start = DateTimeOffset.Parse(times?.Attribute("start")?.Value ?? file.LastWriteTimeUtc.ToString("O"), CultureInfo.InvariantCulture);
            var finish = DateTimeOffset.Parse(times?.Attribute("finish")?.Value ?? file.LastWriteTimeUtc.ToString("O"), CultureInfo.InvariantCulture);
            var groups = results
                .GroupBy(r => GroupOf(r.Attribute("testName")?.Value ?? "?"))
                .Select(g => new TestGroup(g.Key, g.Count(), g.Count(r => r.Attribute("outcome")?.Value == "Passed")))
                .OrderByDescending(g => g.Total)
                .ToArray();
            return new TestProjectSummary(
                project,
                Int(counters, "total", results.Length),
                Int(counters, "passed", results.Count(r => r.Attribute("outcome")?.Value == "Passed")),
                Int(counters, "failed", results.Count(r => r.Attribute("outcome")?.Value == "Failed")),
                results.Count(r => r.Attribute("outcome")?.Value == "NotExecuted"),
                Math.Round((finish - start).TotalSeconds, 2),
                finish,
                groups);
        }
        catch (Exception exception) when (exception is FormatException or System.Xml.XmlException or NullReferenceException)
        {
            return null;
        }
    }

    private static string GroupOf(string testName)
    {
        var name = testName.Split('(')[0];
        var parts = name.Split('.');
        return parts.Length >= 2 ? parts[^2] : name;
    }

    private static int Int(XElement? element, string attribute, int fallback)
        => int.TryParse(element?.Attribute(attribute)?.Value, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static BenchmarkDotNetReport? ParseBenchmarkDotNet(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var runtime = root.TryGetProperty("HostEnvironmentInfo", out var host) && host.TryGetProperty("RuntimeVersion", out var version) ? version.GetString() : null;
            var rows = new List<BenchmarkDotNetRow>();
            foreach (var benchmark in root.GetProperty("Benchmarks").EnumerateArray())
            {
                if (!benchmark.TryGetProperty("Statistics", out var statistics) || statistics.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                double? allocated = benchmark.TryGetProperty("Memory", out var memory) && memory.TryGetProperty("BytesAllocatedPerOperation", out var bytes) && bytes.ValueKind == JsonValueKind.Number
                    ? bytes.GetDouble()
                    : null;
                rows.Add(new BenchmarkDotNetRow(
                    benchmark.GetProperty("Type").GetString() ?? "?",
                    benchmark.TryGetProperty("MethodTitle", out var title) ? title.GetString() ?? "?" : benchmark.GetProperty("Method").GetString() ?? "?",
                    benchmark.TryGetProperty("Parameters", out var parameters) ? parameters.GetString() ?? string.Empty : string.Empty,
                    statistics.GetProperty("Mean").GetDouble(),
                    statistics.GetProperty("Median").GetDouble(),
                    statistics.GetProperty("StandardDeviation").GetDouble(),
                    allocated));
            }

            return new BenchmarkDotNetReport(Path.GetFileName(path), File.GetLastWriteTime(path), runtime, rows);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}
