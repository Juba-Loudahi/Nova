using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Nova.DI.Comparison;

namespace Nova.DI.Dashboard.Services;

public static class ProbeRunner
{
    public const string ProbeArgument = "--probe";

    public static ScenarioOutcome RunIsolated(SafetyScenario scenario, Contender contender)
    {
        var (fileName, prefix) = SelfCommand();
        var info = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var argument in prefix)
        {
            info.ArgumentList.Add(argument);
        }

        info.ArgumentList.Add(ProbeArgument);
        info.ArgumentList.Add(scenario.Id);
        info.ArgumentList.Add(contender.Kind.ToString());
        info.Environment["DOTNET_DbgEnableMiniDump"] = "0";
        info.Environment["DOTNET_EnableCrashReport"] = "0";

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            process.Kill(entireProcessTree: true);
            return new ScenarioOutcome(OutcomeKind.ProcessCrash, "La résolution ne s'est jamais terminée : le processus a dû être tué au bout de 30 secondes.");
        }

        var stdout = output.GetAwaiter().GetResult();
        var stderr = error.GetAwaiter().GetResult();
        var line = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault(l => l.StartsWith('{'));
        if (process.ExitCode == 0 && line is not null)
        {
            return JsonSerializer.Deserialize<ScenarioOutcome>(line, JsonDefaults.Options)!;
        }

        var crash = stderr.Contains("Stack overflow", StringComparison.OrdinalIgnoreCase) ? "StackOverflowException" : $"exit code {process.ExitCode}";
        return new ScenarioOutcome(
            OutcomeKind.ProcessCrash,
            $"Le processus entier a été tué ({crash}). Aucun catch ne peut l'intercepter : sur un serveur web, toutes les requêtes en cours meurent avec lui.",
            crash,
            Trim(stderr));
    }

    public static int RunProbe(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var index = Array.IndexOf(args, ProbeArgument);
        var scenario = SafetyCatalog.All.Single(s => s.Id == args[index + 1]);
        var contender = ComparisonRunner.ContenderByKind(Enum.Parse<ContenderKind>(args[index + 2]));
        ScenarioOutcome? outcome = null;
        var thread = new Thread(() => outcome = scenario.Run(contender), 16 * 1024 * 1024);
        thread.Start();
        thread.Join();
        Console.Out.WriteLine(JsonSerializer.Serialize(outcome, JsonDefaults.Options));
        return 0;
    }

    private static (string FileName, string[] Prefix) SelfCommand()
    {
        var processPath = Environment.ProcessPath!;
        var name = Path.GetFileNameWithoutExtension(processPath);
        if (string.Equals(name, "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return (processPath, [Assembly.GetEntryAssembly()!.Location]);
        }

        return (processPath, []);
    }

    private static string Trim(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(Environment.NewLine, lines.Take(6));
    }
}
