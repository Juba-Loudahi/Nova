using System.Globalization;
using System.Text.Json;

namespace Nova.DI.Dashboard.Services;

public static class HtmlExporter
{
    public static string Render(string webRoot, DashboardSnapshot snapshot)
    {
        var html = File.ReadAllText(Path.Combine(webRoot, "index.html"));
        var css = File.ReadAllText(Path.Combine(webRoot, "app.css"));
        var script = File.ReadAllText(Path.Combine(webRoot, "app.js"));
        var data = JsonSerializer.Serialize(snapshot with { Embedded = true }, JsonDefaults.Options).Replace("</", "<\\/", StringComparison.Ordinal);
        return html
            .Replace("<link rel=\"stylesheet\" href=\"app.css\">", $"<style>{css}</style>", StringComparison.Ordinal)
            .Replace("<script src=\"app.js\"></script>", $"<script>window.NOVA_SNAPSHOT = {data};</script>{Environment.NewLine}<script>{script}</script>", StringComparison.Ordinal);
    }

    public static string FindWebRoot(RepositoryLocator locator)
    {
        string[] candidates =
        [
            Path.Combine(locator.Root, "tools", "Nova.DI.Dashboard", "wwwroot"),
            Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        ];
        return candidates.First(c => File.Exists(Path.Combine(c, "index.html")));
    }

    public static int RunExport(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var output = Value(args, "--export") ?? "nova-di-dashboard.html";
        var profile = Value(args, "--profile") ?? "quick";
        var locator = new RepositoryLocator(AppContext.BaseDirectory);
        var store = new ReportStore(locator);
        if (!args.Contains("--reuse") || store.Latest is null)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Mesures en cours (profil {profile})..."));
            Thread.CurrentThread.Priority = ThreadPriority.Highest;
            store.Save(RunCoordinator.Execute(profile, (step, done, total) => Console.WriteLine($"  [{done + 1}/{total}] {step}")));
        }

        var snapshot = new SnapshotBuilder(store, new XRayService(), new ResultImporters(locator)).Build(null, embedded: true);
        var html = Render(FindWebRoot(locator), snapshot);
        output = Path.IsPathRooted(output) ? output : Path.Combine(locator.Root, output);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, html);
        Console.WriteLine($"Tableau de bord écrit dans {Path.GetFullPath(output)}");
        return 0;
    }

    private static string? Value(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal) ? args[index + 1] : null;
    }
}
