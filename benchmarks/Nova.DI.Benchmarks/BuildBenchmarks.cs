using BenchmarkDotNet.Attributes;
using Nova.DI.Comparison;
using Nova.DI.Comparison.Domain;

namespace Nova.DI.Benchmarks;

[MemoryDiagnoser]
public class BuildBenchmarks
{
    private Registrations _registrations = null!;

    [Params(100, 500)]
    public int Registrations { get; set; }

    [GlobalSetup]
    public void Setup() => _registrations = PerformanceCatalog.ColdStart(Registrations);

    [Benchmark(Baseline = true, Description = "Microsoft")]
    public object? Microsoft() => BuildAndResolve(Contender.Microsoft);

    [Benchmark(Description = "Microsoft (validated)")]
    public object? MicrosoftValidated() => BuildAndResolve(Contender.MicrosoftValidated);

    [Benchmark(Description = "Nova Runtime (validated)")]
    public object? NovaRuntime() => BuildAndResolve(Contender.NovaRuntime);

    [Benchmark(Description = "Nova Dynamic (validated)")]
    public object? NovaDynamic() => BuildAndResolve(Contender.NovaDynamic);

    private object? BuildAndResolve(Contender contender)
    {
        var container = contender.Build(_registrations);
        var result = container.Resolve(typeof(IEnumerable<IColdService>));
        container.Owner.Dispose();
        return result;
    }
}
