using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Running;
using Nova.DI.Comparison;

if (args.Contains("--quick") || args.Contains("--full-harness"))
{
    var settings = args.Contains("--full-harness") ? RunSettings.Full : RunSettings.Quick;
    var output = OptionValue(args, "--json");
    Console.WriteLine($"Nova.DI comparison harness ({(settings == RunSettings.Full ? "full" : "quick")})");
    var environment = ComparisonRunner.Environment();
    Console.WriteLine($"{environment.Runtime} | {environment.OperatingSystem} | {environment.Architecture} | {environment.ProcessorCount} cores | optimized: {environment.IsOptimized}");
    Console.WriteLine();

    var performance = ComparisonRunner.RunPerformance(settings, progress: title => Console.Write($"  {title,-22}\r"));
    foreach (var scenario in performance)
    {
        Console.WriteLine($"{scenario.Title} ({scenario.Description})");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {"new (manual)",-16} {scenario.ManualNs,10:F1} ns {scenario.ManualBytes,8:F0} B"));
        foreach (var result in scenario.Results)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {result.Contender,-16} {result.MedianNs,10:F1} ns {result.AllocatedBytes,8:F0} B   x{result.RatioToMicrosoft:F2}"));
        }

        Console.WriteLine();
    }

    var cold = ComparisonRunner.RunColdStart(settings);
    Console.WriteLine($"Cold start ({cold[0].Registrations} registrations)");
    foreach (var result in cold)
    {
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {result.Contender,-22} build {result.BuildMs,8:F2} ms   build + first resolve {result.BuildAndFirstResolveMs,8:F2} ms   next resolve {result.SecondResolveUs,8:F1} us"));
    }

    if (output is not null)
    {
        var report = new { Environment = environment, Performance = performance, ColdStart = cold };
        var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new JsonStringEnumConverter());
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(report, options));
        Console.WriteLine($"Report written to {Path.GetFullPath(output)}");
    }

    return;
}

var defaults = DefaultConfig.Instance;
var config = ManualConfig.CreateEmpty()
    .AddColumnProvider(defaults.GetColumnProviders().ToArray())
    .AddLogger(defaults.GetLoggers().ToArray())
    .AddAnalyser(defaults.GetAnalysers().ToArray())
    .AddValidator(defaults.GetValidators().ToArray())
    .AddExporter(JsonExporter.Full)
    .WithOptions(ConfigOptions.JoinSummary);
BenchmarkSwitcher.FromAssembly(typeof(Nova.DI.Benchmarks.ContainerBenchmarks).Assembly).Run(args, config);

static string? OptionValue(string[] arguments, string name)
{
    var index = Array.IndexOf(arguments, name);
    return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
}
