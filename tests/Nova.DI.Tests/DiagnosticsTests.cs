namespace Nova.DI.Tests;

public sealed class DiagnosticsTests
{
    [Fact]
    public void Dependency_tree_describes_the_whole_graph()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        using var provider = services.BuildServiceProvider();

        var tree = provider.Diagnostics.DescribeDependencyTree(typeof(IBaz));

        Assert.Equal("IBaz", tree.Service);
        Assert.Equal("Baz", tree.Implementation);
        Assert.Equal("Transient", tree.Lifetime);
        Assert.Equal(["Singleton", "Scoped"], tree.Dependencies.Select(d => d.Lifetime));
        Assert.Equal(4, tree.Count);
        Assert.Equal(3, tree.Depth);
    }

    [Fact]
    public void Dependency_tree_of_an_unknown_service_throws()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        Assert.Throws<ResolutionException>(() => provider.Diagnostics.DescribeDependencyTree(typeof(IFoo)));
    }

    [Fact]
    public void Analyze_reports_every_problem_without_throwing()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<SingletonConsumer>();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();
        services.AddTransient<IBaz, Baz>();
        services.AddTransient<IFoo, FooA>();
        services.AddSingleton<BarWithFoo>();
        services.AddTransient<Disposable>();
        services.AddScoped<AsyncOnlyDisposable>();
        services.AddSingleton<IFoo, FooB>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false });

        var findings = provider.Diagnostics.Analyze();
        var codes = findings.Select(f => f.Code).ToHashSet();

        Assert.Contains(FindingCodes.CaptiveDependency, codes);
        Assert.Contains(FindingCodes.CircularDependency, codes);
        Assert.Contains(FindingCodes.MissingDependency, codes);
        Assert.Contains(FindingCodes.DisposableTransient, codes);
        Assert.Contains(FindingCodes.AsyncOnlyDisposable, codes);
        Assert.Contains(FindingCodes.ShadowedRegistration, codes);
        Assert.Equal(FindingSeverity.Error, findings[0].Severity);
    }

    [Fact]
    public void Analyze_warns_about_transients_captured_by_singletons()
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        services.AddSingleton<IBar, BarWithFoo>();
        using var provider = services.BuildServiceProvider();

        var finding = Assert.Single(provider.Diagnostics.Analyze(), f => f.Code == FindingCodes.TransientCapturedBySingleton);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Contains("IFoo", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Clean_configuration_has_no_errors_or_warnings()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        using var provider = services.BuildServiceProvider();

        Assert.DoesNotContain(provider.Diagnostics.Analyze(), f => f.Severity != FindingSeverity.Info);
    }

    [Fact]
    public void Root_disposable_transients_are_tracked_and_reported()
    {
        var services = new ServiceCollection();
        services.AddTransient<Disposable>();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<Disposable>();
        provider.GetRequiredService<Disposable>();

        var statistics = provider.Diagnostics.GetStatistics();
        Assert.Equal(2, statistics.RootDisposableTransients);
        Assert.Equal(2, statistics.RootTrackedDisposables);
        Assert.Equal([typeof(Disposable)], provider.Diagnostics.RootDisposableTransientTypes);
        Assert.Contains(provider.Diagnostics.Analyze(), f => f.Code == FindingCodes.RootDisposableTransient);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Strict_policy_refuses_disposable_transients_from_the_root(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<Disposable>();
        services.AddTransient<IFoo, FooA>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            Mode = mode,
            CompilationThreshold = 1,
            RootDisposableTransients = RootDisposableTransientPolicy.Throw,
        });

        Assert.Throws<ScopeValidationException>(() => provider.GetService<Disposable>());
        Assert.NotNull(provider.GetService<IFoo>());
        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetService<Disposable>());
        Assert.Equal(0, provider.Diagnostics.GetStatistics().RootTrackedDisposables);
    }

    [Fact]
    public void Statistics_reflect_the_container_activity()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Compiled });
        using (var scope = provider.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IBar>();
        }

        var statistics = provider.Diagnostics.GetStatistics();
        Assert.Equal(2, statistics.Registrations);
        Assert.Equal(1, statistics.ScopesCreated);
        Assert.Equal(1, statistics.ScopesDisposed);
        Assert.Equal(1, statistics.ResolvedServiceTypes);
        Assert.Equal(1, statistics.CompiledServiceTypes);
        Assert.Equal(1, statistics.RootCachedInstances);
        Assert.Equal(ResolverMode.Compiled, statistics.Mode);
        Assert.True(statistics.PlannedCallSites >= 2);
        Assert.True(statistics.BuildDuration > TimeSpan.Zero);
    }

    [Fact]
    public void Graph_exports_contain_every_node_and_edge()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        using var provider = services.BuildServiceProvider();

        var dot = provider.Diagnostics.ExportGraphviz();
        var mermaid = provider.Diagnostics.ExportMermaid();

        Assert.StartsWith("digraph Container {", dot, StringComparison.Ordinal);
        Assert.Contains("BarWithFoo", dot, StringComparison.Ordinal);
        Assert.Equal(3, dot.Split("->").Length - 1);
        Assert.StartsWith("graph LR", mermaid, StringComparison.Ordinal);
        Assert.Equal(3, mermaid.Split("-->").Length - 1);
        Assert.Contains(":::singleton", mermaid, StringComparison.Ordinal);
    }

    [Fact]
    public void Registrations_are_exposed()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        using var provider = services.BuildServiceProvider();

        Assert.Equal(typeof(IFoo), Assert.Single(provider.Diagnostics.Registrations).ServiceType);
    }
}
