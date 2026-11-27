namespace Nova.DI.Tests;

public sealed class ValidationTests
{
    [Fact]
    public void Circular_dependency_is_detected_at_build_with_its_exact_path()
    {
        var services = new ServiceCollection();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());

        var circular = Assert.IsType<CircularDependencyException>(exception.InnerExceptions[0]);
        Assert.Equal([typeof(CycleA), typeof(CycleB), typeof(CycleA)], circular.Path);
        Assert.Contains("CycleA -> CycleB -> CycleA", circular.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Indirect_and_self_cycles_are_detected()
    {
        var services = new ServiceCollection();
        services.AddScoped<CycleX>();
        services.AddScoped<CycleY>();
        services.AddScoped<CycleZ>();
        services.AddSingleton<SelfCycle>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());

        var paths = exception.InnerExceptions.Cast<CircularDependencyException>().Select(e => e.Path).ToArray();
        Assert.Equal([typeof(CycleX), typeof(CycleY), typeof(CycleZ), typeof(CycleX)], paths[0]);
        Assert.Equal([typeof(SelfCycle), typeof(SelfCycle)], paths[^1]);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Cycle_is_detected_at_resolution_when_validation_is_disabled(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();
        using var provider = Modes.Build(services, mode, validateOnBuild: false);

        var exception = Assert.Throws<CircularDependencyException>(() => provider.GetService<CycleA>());
        Assert.Equal([typeof(CycleA), typeof(CycleB), typeof(CycleA)], exception.Path);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Cycle_through_a_factory_raises_an_exception_instead_of_crashing(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sp => new FactoryCycleA(sp.GetRequiredService<FactoryCycleB>()));
        services.AddTransient<FactoryCycleB>();
        using var provider = Modes.Build(services, mode);

        var exception = Assert.ThrowsAny<Exception>(() => provider.GetService<FactoryCycleA>());
        Assert.True(exception is CircularDependencyException or InsufficientExecutionStackException, exception.GetType().Name);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Cycle_through_transient_factories_is_stopped_by_the_stack_guard(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(sp => new FactoryCycleA(sp.GetRequiredService<FactoryCycleB>()));
        services.AddTransient(sp => new FactoryCycleB(sp.GetRequiredService<FactoryCycleA>()));
        using var provider = Modes.Build(services, mode);

        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                provider.GetService<FactoryCycleA>();
            }
            catch (InsufficientExecutionStackException exception)
            {
                caught = exception;
            }
        }, 1024 * 1024);
        thread.Start();
        thread.Join();

        Assert.IsType<InsufficientExecutionStackException>(caught);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scoped_cycle_through_a_factory_is_reported_with_its_path(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped(sp => new FactoryCycleA(sp.GetRequiredService<FactoryCycleB>()));
        services.AddScoped<FactoryCycleB>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var exception = Assert.Throws<CircularDependencyException>(() => scope.ServiceProvider.GetService<FactoryCycleA>());
        Assert.Equal(typeof(FactoryCycleA), exception.Path[0]);
        Assert.Equal(typeof(FactoryCycleA), exception.Path[^1]);
        Assert.Contains(typeof(FactoryCycleB), exception.Path);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Constructor_resolving_itself_through_the_provider_is_stopped(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<SelfResolving>();
        using var provider = Modes.Build(services, mode);

        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                provider.GetService<SelfResolving>();
            }
            catch (InsufficientExecutionStackException exception)
            {
                caught = exception;
            }
        }, 1024 * 1024);
        thread.Start();
        thread.Join();

        Assert.IsType<InsufficientExecutionStackException>(caught);
    }

    [Fact]
    public void Captive_dependency_is_rejected_at_build()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<SingletonConsumer>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());

        var captive = Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
        Assert.Equal(typeof(SingletonConsumer), captive.SingletonService);
        Assert.Equal(typeof(ScopedDependency), captive.ScopedService);
        Assert.Contains("IServiceScopeFactory", captive.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Indirect_captive_through_a_transient_is_rejected()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddTransient<TransientMiddle>();
        services.AddSingleton<IndirectSingletonConsumer>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
    }

    [Fact]
    public void Captive_hidden_behind_another_parameter_is_detected()
    {
        var services = new ServiceCollection();
        services.AddScoped<IFoo, FooA>();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<SecondParameterCaptive>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        var captive = Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
        Assert.Equal(typeof(IFoo), captive.ScopedService);
    }

    [Fact]
    public void Captive_inside_a_collection_is_detected()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IFoo, FooB>();
        services.AddSingleton<NeedsAllFoos>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        var captive = Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
        Assert.Equal(typeof(IFoo), captive.ScopedService);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Captive_is_also_detected_at_resolution(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<SingletonConsumer>();
        using var provider = Modes.Build(services, mode, validateOnBuild: false);
        using var scope = provider.CreateScope();

        Assert.Throws<CaptiveDependencyException>(() => scope.ServiceProvider.GetService<SingletonConsumer>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scoped_cannot_be_resolved_from_the_root(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddTransient<TransientMiddle>();
        using var provider = Modes.Build(services, mode);

        var direct = Assert.Throws<ScopeValidationException>(() => provider.GetService<ScopedDependency>());
        Assert.Contains("silently become a singleton", direct.Message, StringComparison.Ordinal);

        var indirect = Assert.Throws<ScopeValidationException>(() => provider.GetService<TransientMiddle>());
        Assert.Contains("depends on the scoped service 'ScopedDependency'", indirect.Message, StringComparison.Ordinal);

        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetService<TransientMiddle>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scope_validation_can_be_disabled(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<SingletonConsumer>();
        using var provider = Modes.Build(services, mode, validateOnBuild: false, validateScopes: false);

        var fromRoot = provider.GetRequiredService<ScopedDependency>();
        Assert.Same(fromRoot, provider.GetRequiredService<ScopedDependency>());
        Assert.NotNull(provider.GetService<SingletonConsumer>());
    }

    [Fact]
    public void Transient_depending_on_scoped_is_valid()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddTransient<TransientMiddle>();

        using var provider = services.BuildServiceProvider();
    }

    [Fact]
    public void Missing_dependency_is_reported_at_build_with_the_path()
    {
        var services = new ServiceCollection();
        services.AddTransient<IBaz, Baz>();
        services.AddSingleton<IFoo, FooA>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());

        var missing = Assert.IsType<ResolutionException>(Assert.Single(exception.InnerExceptions));
        Assert.Contains("'IBar'", missing.Message, StringComparison.Ordinal);
        Assert.Contains("constructor of 'Baz'", missing.Message, StringComparison.Ordinal);
        Assert.Contains("IBaz(Baz)", missing.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void All_errors_are_reported_together()
    {
        var services = new ServiceCollection();
        services.AddTransient<IBaz, Baz>();
        services.AddTransient<BarWithFoo>();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());

        Assert.Equal(4, exception.InnerExceptions.Count);
        Assert.Contains("4 registration(s)", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_validation_creates_no_instance()
    {
        var counter = new Counter();
        var services = new ServiceCollection();
        services.AddSingleton(counter);
        services.AddSingleton<CountingService>();
        services.AddScoped<IFoo>(_ =>
        {
            counter.Increment();
            return new FooA();
        });

        using var provider = services.BuildServiceProvider();

        Assert.Equal(0, counter.Value);
    }

    [Fact]
    public void Validation_can_be_disabled()
    {
        var services = new ServiceCollection();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false });
        Assert.NotNull(provider);
    }

    [Fact]
    public void Options_builder_composes_settings()
    {
        var services = new ServiceCollection();
        services.AddTransient<CycleA>();
        services.AddTransient<CycleB>();

        using var provider = services.BuildServiceProvider(o => o.ValidateOnBuild(false).ValidateScopes(false).UseMode(ResolverMode.Runtime, 5));

        Assert.False(provider.Options.ValidateOnBuild);
        Assert.False(provider.Options.ValidateScopes);
        Assert.Equal(ResolverMode.Runtime, provider.Options.Mode);
        Assert.Equal(5, provider.Options.CompilationThreshold);
    }

    [Fact]
    public void Exceptions_share_a_common_root()
    {
        Assert.IsAssignableFrom<InvalidOperationException>(new DependencyInjectionException("x"));
        Assert.IsAssignableFrom<DependencyInjectionException>(ResolutionException.NotRegistered(typeof(IFoo)));
        Assert.IsAssignableFrom<DependencyInjectionException>(new CircularDependencyException([typeof(IFoo)]));
        Assert.IsAssignableFrom<DependencyInjectionException>(new CaptiveDependencyException(typeof(IFoo), typeof(IBar)));
        Assert.IsAssignableFrom<DependencyInjectionException>(ScopeValidationException.ResolvedFromRoot(typeof(IFoo), typeof(IBar)));
    }

    [Fact]
    public void Messages_name_the_types_involved()
    {
        Assert.Contains("IFoo", ResolutionException.NotRegistered(typeof(IFoo)).Message, StringComparison.Ordinal);
        Assert.Contains("services.AddScoped<IFoo", ResolutionException.NotRegistered(typeof(IFoo)).Message, StringComparison.Ordinal);
        Assert.Contains("'k'", ResolutionException.NotRegistered(typeof(IFoo), "k").Message, StringComparison.Ordinal);
        var circular = new CircularDependencyException([typeof(IFoo), typeof(IBar), typeof(IFoo)]);
        Assert.Contains("IFoo -> IBar -> IFoo", circular.Message, StringComparison.Ordinal);
        Assert.Equal([typeof(IFoo), typeof(IBar), typeof(IFoo)], circular.Path);
        var captive = new CaptiveDependencyException(typeof(IFoo), typeof(IBar));
        Assert.Contains("'IFoo'", captive.Message, StringComparison.Ordinal);
        Assert.Contains("'IBar'", captive.Message, StringComparison.Ordinal);
        Assert.Contains("'IBar'", ScopeValidationException.ResolvedFromRoot(typeof(IFoo), typeof(IBar)).Message, StringComparison.Ordinal);
    }

    public sealed class FactoryCycleA
    {
        public FactoryCycleA(FactoryCycleB b) => B = b;

        public FactoryCycleB B { get; }
    }

    public sealed class FactoryCycleB
    {
        public FactoryCycleB(FactoryCycleA a) => A = a;

        public FactoryCycleA A { get; }
    }

    public sealed class SelfResolving
    {
        public SelfResolving(IServiceProvider provider) => Next = provider.GetService<SelfResolving>();

        public SelfResolving? Next { get; }
    }

    public sealed class CountingService
    {
        public CountingService(Counter counter) => counter.Increment();
    }
}
