namespace Nova.DI.Tests;

public sealed class LifetimeTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Singleton_is_the_same_across_scopes_and_root(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        using var provider = Modes.Build(services, mode);
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var fromRoot = Modes.Resolve<IFoo>(provider);
        Assert.Same(fromRoot, Modes.Resolve<IFoo>(scope1.ServiceProvider));
        Assert.Same(fromRoot, Modes.Resolve<IFoo>(scope2.ServiceProvider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scoped_is_shared_within_a_scope_and_distinct_between_scopes(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<IFoo, FooA>();
        using var provider = Modes.Build(services, mode);
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var first = Modes.Resolve<IFoo>(scope1.ServiceProvider);
        Assert.Same(first, Modes.Resolve<IFoo>(scope1.ServiceProvider));
        Assert.NotSame(first, Modes.Resolve<IFoo>(scope2.ServiceProvider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Transient_is_always_new(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        using var provider = Modes.Build(services, mode);

        var instances = Enumerable.Range(0, 5).Select(_ => provider.GetRequiredService<IFoo>()).ToArray();
        Assert.Equal(5, instances.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Transient_injected_twice_gives_two_instances(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        services.AddTransient<NeedsFooTwice>();
        using var provider = Modes.Build(services, mode);

        var consumer = Modes.Resolve<NeedsFooTwice>(provider);
        Assert.NotSame(consumer.First, consumer.Second);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scoped_injected_twice_gives_the_same_instance(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<IFoo, FooA>();
        services.AddScoped<NeedsFooTwice>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var consumer = Modes.Resolve<NeedsFooTwice>(scope.ServiceProvider);
        Assert.Same(consumer.First, consumer.Second);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Graph_is_built_with_the_declared_lifetimes(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var first = (Baz)Modes.Resolve<IBaz>(scope.ServiceProvider);
        var second = (Baz)scope.ServiceProvider.GetRequiredService<IBaz>();

        Assert.NotSame(first, second);
        Assert.Same(first.Bar, second.Bar);
        Assert.Same(first.Foo, ((BarWithFoo)first.Bar).Foo);
        Assert.Same(provider.GetRequiredService<IFoo>(), first.Foo);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Last_registration_wins(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        Assert.IsType<FooB>(Modes.Resolve<IFoo>(provider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Unknown_service_returns_null_and_required_throws(ResolverMode mode)
    {
        using var provider = Modes.Build(new ServiceCollection(), mode);

        Assert.Null(provider.GetService<IFoo>());
        var exception = Assert.Throws<ResolutionException>(() => provider.GetRequiredService<IFoo>());
        Assert.Contains("IFoo", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Factory_receives_the_current_scope(ResolverMode mode)
    {
        IServiceProvider? received = null;
        var services = new ServiceCollection();
        services.AddScoped<IFoo>(sp =>
        {
            received = sp;
            return new FooA();
        });
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IFoo>();

        Assert.Same(scope.ServiceProvider, received);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Factory_can_return_null(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo>(_ => null!);
        services.AddTransient<IBar>(_ => null!);
        using var provider = Modes.Build(services, mode);

        Assert.Null(provider.GetService<IFoo>());
        Assert.Null(provider.GetService<IFoo>());
        Assert.Null(provider.GetService<IBar>());
        Assert.Null(provider.GetService<IBar>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Registered_instance_is_returned_as_is(ResolverMode mode)
    {
        var instance = new FooA();
        var services = new ServiceCollection();
        services.AddSingleton<IFoo>(instance);
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        Assert.Same(instance, Modes.Resolve<IFoo>(provider));
        Assert.Same(instance, Modes.Resolve<IFoo>(scope.ServiceProvider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Built_in_services_are_always_resolvable(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<NeedsProvider>();
        services.AddSingleton<SingletonNeedsProvider>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var scoped = Modes.Resolve<NeedsProvider>(scope.ServiceProvider);
        var singleton = Modes.Resolve<SingletonNeedsProvider>(scope.ServiceProvider);

        Assert.Same(scope.ServiceProvider, scoped.Provider);
        Assert.Same(provider, scoped.ScopeFactory);
        Assert.Same(provider.RootServiceProvider, singleton.Provider);
        Assert.Same(provider, provider.GetRequiredService<IServiceScopeFactory>());
        Assert.Same(provider, provider.GetRequiredService<IServiceProviderIsService>());
        Assert.Same(provider, provider.GetRequiredService<IServiceProviderIsKeyedService>());
        Assert.Same(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<IServiceProvider>());
        Assert.Same(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<IKeyedServiceProvider>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Value_types_and_default_values_are_injected(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<OptionalParameters>();
        using var provider = Modes.Build(services, mode);

        var instance = Modes.Resolve<OptionalParameters>(provider);
        Assert.Equal(5, instance.Number);
        Assert.Equal(CancellationToken.None, instance.Token);
        Assert.Null(instance.NullableNumber);
        Assert.Null(instance.Text);
        Assert.Equal(Color.Green, instance.Color);
        Assert.Null(instance.Bar);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Optional_parameter_uses_the_service_when_registered(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<OptionalParameters>();
        services.AddSingleton<IBar, Bar>();
        using var provider = Modes.Build(services, mode);

        Assert.NotNull(Modes.Resolve<OptionalParameters>(provider).Bar);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Constructor_exception_is_not_wrapped_and_not_cached(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Counter());
        services.AddScoped<FailsOnce>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var exception = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetService<FailsOnce>());
        Assert.Equal("first attempt fails", exception.Message);
        Assert.NotNull(scope.ServiceProvider.GetService<FailsOnce>());
    }

    [Fact]
    public void Open_generic_type_cannot_be_requested()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        Assert.Throws<ArgumentException>(() => provider.GetService(typeof(IRepository<>)));
    }

    [Fact]
    public void Null_type_is_rejected()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        Assert.Throws<ArgumentNullException>(() => provider.GetService(null!));
    }

    public sealed class SingletonNeedsProvider
    {
        public SingletonNeedsProvider(IServiceProvider provider) => Provider = provider;

        public IServiceProvider Provider { get; }
    }
}
