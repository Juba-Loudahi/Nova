using BenchmarkDotNet.Attributes;
using Nova.DI.Comparison;

namespace Nova.DI.Benchmarks;

[MemoryDiagnoser]
public class ContainerBenchmarks
{
    private Func<object?> _manual = null!;
    private Func<object?> _microsoft = null!;
    private Func<object?> _novaRuntime = null!;
    private Func<object?> _novaCompiled = null!;
    private Func<object?> _novaDynamic = null!;
    private readonly List<IDisposable> _owned = [];

    [ParamsSource(nameof(Scenarios))]
    public string Scenario { get; set; } = "transient-graph";

    public static IEnumerable<string> Scenarios => PerformanceCatalog.All.Select(s => s.Id);

    [GlobalSetup]
    public void Setup()
    {
        var scenario = PerformanceCatalog.All.Single(s => s.Id == Scenario);
        _manual = scenario.Manual ?? (static () => null);
        _microsoft = Prepare(scenario, Contender.Microsoft);
        _novaRuntime = Prepare(scenario, Contender.NovaRuntime);
        _novaCompiled = Prepare(scenario, Contender.NovaCompiled);
        _novaDynamic = Prepare(scenario, Contender.NovaDynamic);
        Thread.Sleep(200);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        foreach (var owned in _owned)
        {
            owned.Dispose();
        }

        _owned.Clear();
    }

    [Benchmark(Description = "new (manual)")]
    public object? Manual() => _manual();

    [Benchmark(Baseline = true)]
    public object? Microsoft() => _microsoft();

    [Benchmark(Description = "Nova Runtime")]
    public object? NovaRuntime() => _novaRuntime();

    [Benchmark(Description = "Nova Compiled")]
    public object? NovaCompiled() => _novaCompiled();

    [Benchmark(Description = "Nova Dynamic")]
    public object? NovaDynamic() => _novaDynamic();

    private Func<object?> Prepare(PerformanceScenario scenario, Contender contender)
    {
        var container = contender.Build(scenario.Registrations);
        _owned.Add(container.Owner);
        var operation = scenario.CreateOperation(container, out var state);
        if (state is not null)
        {
            _owned.Insert(0, state);
        }

        for (var i = 0; i < 10; i++)
        {
            operation();
        }

        return operation;
    }
}
