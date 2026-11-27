namespace Nova.DI.Tests;

public sealed class KeyedServiceTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Keyed_services_are_isolated_by_key(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("a");
        services.AddKeyedSingleton<IFoo, FooB>("b");
        using var provider = Modes.Build(services, mode);

        Assert.IsType<FooA>(provider.GetRequiredKeyedService<IFoo>("a"));
        Assert.IsType<FooB>(provider.GetRequiredKeyedService<IFoo>("b"));
        Assert.Same(provider.GetKeyedService<IFoo>("a"), provider.GetKeyedService<IFoo>("a"));
        Assert.Null(provider.GetService<IFoo>());
        Assert.Null(provider.GetKeyedService<IFoo>("c"));
        Assert.Throws<ResolutionException>(() => provider.GetRequiredKeyedService<IFoo>("c"));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Keyed_parameter_is_injected(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("a");
        services.AddKeyedSingleton<IFoo, FooB>("b");
        services.AddTransient<NeedsKeyedFoos>();
        using var provider = Modes.Build(services, mode);

        var consumer = Modes.Resolve<NeedsKeyedFoos>(provider);
        Assert.IsType<FooA>(consumer.A);
        Assert.IsType<FooB>(consumer.B);
        Assert.Same(provider.GetKeyedService<IFoo>("a"), consumer.A);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Service_key_is_injected(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedTransient<KeyAware>("tenant-1");
        services.AddKeyedTransient<KeyAware>(KeyedService.AnyKey);
        using var provider = Modes.Build(services, mode);

        Assert.Equal("tenant-1", provider.GetRequiredKeyedService<KeyAware>("tenant-1").Key);
        Assert.Equal("tenant-42", provider.GetRequiredKeyedService<KeyAware>("tenant-42").Key);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Any_key_registration_is_a_fallback_with_one_instance_per_key(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>(KeyedService.AnyKey);
        services.AddKeyedSingleton<IFoo, FooB>("special");
        using var provider = Modes.Build(services, mode);

        var x = provider.GetRequiredKeyedService<IFoo>("x");
        Assert.IsType<FooA>(x);
        Assert.Same(x, provider.GetRequiredKeyedService<IFoo>("x"));
        Assert.NotSame(x, provider.GetRequiredKeyedService<IFoo>("y"));
        Assert.IsType<FooB>(provider.GetRequiredKeyedService<IFoo>("special"));
        Assert.Throws<ResolutionException>(() => provider.GetKeyedService<IFoo>(KeyedService.AnyKey));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Keyed_collections(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("a");
        services.AddKeyedSingleton<IFoo, FooB>("a");
        services.AddKeyedSingleton<IFoo, FooA>("b");
        services.AddSingleton<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        Assert.Equal(2, provider.GetKeyedServices<IFoo>("a").Count());
        Assert.Single(provider.GetKeyedServices<IFoo>("b"));
        Assert.Equal(3, provider.GetKeyedServices<IFoo>(KeyedService.AnyKey).Count());
        Assert.Single(provider.GetServices<IFoo>());
        Assert.Same(provider.GetKeyedService<IFoo>("a"), provider.GetKeyedServices<IFoo>("a").Last());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Keyed_factory_receives_the_key(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddKeyedScoped<KeyAware>(KeyedService.AnyKey, (_, key) => new KeyAware((string)key!));
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        Assert.Equal("eu", scope.ServiceProvider.GetRequiredKeyedService<KeyAware>("eu").Key);
        Assert.Same(scope.ServiceProvider.GetKeyedService<KeyAware>("eu"), scope.ServiceProvider.GetKeyedService<KeyAware>("eu"));
    }

    [Fact]
    public void Missing_keyed_dependency_is_reported_at_build()
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("a");
        services.AddTransient<NeedsKeyedFoos>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        Assert.Contains("'b'", exception.InnerExceptions[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IsKeyedService_answers_without_building()
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("a");
        services.AddKeyedSingleton<IBar, Bar>(KeyedService.AnyKey);
        using var provider = services.BuildServiceProvider();

        Assert.True(provider.IsKeyedService(typeof(IFoo), "a"));
        Assert.False(provider.IsKeyedService(typeof(IFoo), "z"));
        Assert.True(provider.IsKeyedService(typeof(IBar), "anything"));
        Assert.False(provider.IsService(typeof(IFoo)));
    }

    [Fact]
    public void Inherited_key_flows_to_dependencies()
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IFoo, FooA>("x");
        services.AddKeyedSingleton<IFoo, FooB>("y");
        services.AddKeyedTransient<InheritsKey>(KeyedService.AnyKey);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false });

        Assert.IsType<FooA>(provider.GetRequiredKeyedService<InheritsKey>("x").Foo);
        Assert.IsType<FooB>(provider.GetRequiredKeyedService<InheritsKey>("y").Foo);
    }

    public sealed class NeedsKeyedFoos
    {
        public NeedsKeyedFoos([FromKeyedServices("a")] IFoo a, [FromKeyedServices("b")] IFoo b)
        {
            A = a;
            B = b;
        }

        public IFoo A { get; }

        public IFoo B { get; }
    }

    public sealed class KeyAware
    {
        public KeyAware([ServiceKey] string key) => Key = key;

        public string Key { get; }
    }

    public sealed class InheritsKey
    {
        public InheritsKey([FromKeyedServices] IFoo foo) => Foo = foo;

        public IFoo Foo { get; }
    }
}
