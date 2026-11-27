using Nova.DI.Internal;

namespace Nova.DI.Tests;

public sealed class EngineTests
{
    [Fact]
    public void Compiled_engine_creates_singleton_dependencies_once()
    {
        var counter = new Counter();
        var services = new ServiceCollection();
        services.AddSingleton(counter);
        services.AddSingleton<CountedSingleton>();
        services.AddTransient<UsesSingletonA>();
        services.AddTransient<UsesSingletonB>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Compiled });

        var a = provider.GetRequiredService<UsesSingletonA>();
        var b = provider.GetRequiredService<UsesSingletonB>();

        Assert.Equal(1, counter.Value);
        Assert.Same(a.Singleton, b.Singleton);
    }

    [Fact]
    public void Compiled_engine_marks_accessors_as_compiled_immediately()
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Compiled });

        provider.GetRequiredService<IFoo>();

        Assert.Equal(1, provider.Diagnostics.GetStatistics().CompiledServiceTypes);
    }

    [Fact]
    public void Runtime_engine_never_compiles()
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Runtime });

        for (var i = 0; i < 50; i++)
        {
            provider.GetRequiredService<IFoo>();
        }

        Assert.Equal(0, provider.Diagnostics.GetStatistics().CompiledServiceTypes);
    }

    [Fact]
    public async Task Dynamic_engine_compiles_after_the_threshold()
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Dynamic, CompilationThreshold = 3 });

        provider.GetRequiredService<IFoo>();
        provider.GetRequiredService<IFoo>();
        await Task.Delay(50);
        Assert.Equal(0, provider.Diagnostics.GetStatistics().CompiledServiceTypes);

        provider.GetRequiredService<IFoo>();
        await ConcurrencyTests.WaitUntilAsync(() => provider.Diagnostics.GetStatistics().CompiledServiceTypes == 1);
        Assert.IsType<FooA>(provider.GetRequiredService<IFoo>());
    }

    [Fact]
    public void Dynamic_engine_stays_interpreted_when_compilation_fails()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Counter());
        services.AddSingleton<FailsOnce>();
        services.AddTransient<NeedsFailsOnce>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Dynamic, CompilationThreshold = 1 });

        Assert.Throws<InvalidOperationException>(() => provider.GetService<NeedsFailsOnce>());
        Assert.NotNull(provider.GetService<NeedsFailsOnce>());
    }

    [Fact]
    public void Compiled_code_is_equivalent_to_the_interpreter()
    {
        var plan = BuildPlan(out var provider);
        using (provider)
        {
            using var scope = (ServiceScope)provider.CreateScope();
            var interpreted = RuntimeResolver.Instance.Resolve(plan, scope);
            var compiled = new ExpressionResolverBuilder(provider.RootScope).Build(plan)(scope);

            var a = Assert.IsType<Baz>(interpreted);
            var b = Assert.IsType<Baz>(compiled);
            Assert.NotSame(a, b);
            Assert.Same(a.Bar, b.Bar);
            Assert.Same(a.Foo, b.Foo);
        }
    }

    [Theory]
    [InlineData(ResolverMode.Runtime)]
    [InlineData(ResolverMode.Compiled)]
    public void Hot_path_allocates_only_the_requested_objects(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddTransient<IBar, BarWithFoo>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = mode });
        for (var i = 0; i < 100; i++)
        {
            provider.GetService(typeof(IBar));
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            provider.GetService(typeof(IBar));
        }

        var perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / 1000.0;
        var expected = mode == ResolverMode.Compiled ? 24 : 120;
        Assert.True(perCall <= expected, $"{perCall} bytes per resolution");
    }

    [Fact]
    public void Unknown_mode_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().BuildServiceProvider(new ServiceProviderOptions { Mode = (ResolverMode)99 }));
    }

    private static ServiceCallSite BuildPlan(out ServiceProvider provider)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Runtime });
        return provider.CallSiteFactory.GetCallSite(new ServiceIdentifier(typeof(IBaz)), new CallSiteChain())!;
    }

    public sealed class CountedSingleton
    {
        public CountedSingleton(Counter counter) => counter.Increment();
    }

    public sealed class UsesSingletonA
    {
        public UsesSingletonA(CountedSingleton singleton) => Singleton = singleton;

        public CountedSingleton Singleton { get; }
    }

    public sealed class UsesSingletonB
    {
        public UsesSingletonB(CountedSingleton singleton) => Singleton = singleton;

        public CountedSingleton Singleton { get; }
    }

    public sealed class NeedsFailsOnce
    {
        public NeedsFailsOnce(FailsOnce dependency)
        {
        }
    }
}
