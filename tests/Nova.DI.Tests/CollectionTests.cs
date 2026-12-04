namespace Nova.DI.Tests;

public sealed class CollectionTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Last_registration_wins_and_is_shared_with_the_collection(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        var single = Modes.Resolve<IFoo>(provider);
        var all = provider.GetServices<IFoo>().ToArray();

        Assert.IsType<FooB>(single);
        Assert.Equal(2, all.Length);
        Assert.IsType<FooA>(all[0]);
        Assert.Same(single, all[1]);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_follows_registration_order(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooB>();
        services.AddTransient<IFoo, FooA>();
        services.AddTransient<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        var types = Modes.Resolve<IEnumerable<IFoo>>(provider).Select(f => f.GetType()).ToArray();
        Assert.Equal([typeof(FooB), typeof(FooA), typeof(FooB)], types);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_is_empty_when_nothing_is_registered(ResolverMode mode)
    {
        using var provider = Modes.Build(new ServiceCollection(), mode);

        Assert.Empty(Modes.Resolve<IEnumerable<IFoo>>(provider));
        Assert.True(provider.IsService(typeof(IEnumerable<IFoo>)));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_elements_keep_their_own_lifetime(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IFoo, FooB>();
        services.AddTransient<IFoo, FooA>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var first = Modes.Resolve<IEnumerable<IFoo>>(scope.ServiceProvider).ToArray();
        var second = scope.ServiceProvider.GetRequiredService<IEnumerable<IFoo>>().ToArray();

        Assert.Same(first[0], second[0]);
        Assert.Same(first[1], second[1]);
        Assert.NotSame(first[2], second[2]);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_of_singletons_is_cached_like_microsoft(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        Assert.Same(Modes.Resolve<IEnumerable<IFoo>>(provider), provider.GetRequiredService<IEnumerable<IFoo>>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_with_transients_is_a_new_array_each_time(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddTransient<IFoo, FooB>();
        using var provider = Modes.Build(services, mode);

        Assert.NotSame(Modes.Resolve<IEnumerable<IFoo>>(provider), provider.GetRequiredService<IEnumerable<IFoo>>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_can_be_injected(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo, FooB>();
        services.AddTransient<NeedsAllFoos>();
        using var provider = Modes.Build(services, mode);

        var consumer = Modes.Resolve<NeedsAllFoos>(provider);
        Assert.Equal(2, consumer.Foos.Count);
        Assert.Same(provider.GetRequiredService<IFoo>(), consumer.Foos[1]);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_mixes_exact_and_open_generic_registrations(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        services.AddTransient<IRepository<Order>, SpecialOrderRepository>();
        services.AddTransient(typeof(IRepository<>), typeof(SingleArgumentGeneric<>));
        using var provider = Modes.Build(services, mode);

        var types = Modes.Resolve<IEnumerable<IRepository<Order>>>(provider).Select(r => r.GetType()).ToArray();
        Assert.Equal([typeof(Repository<Order>), typeof(SpecialOrderRepository), typeof(SingleArgumentGeneric<Order>)], types);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Collection_skips_elements_whose_constraints_are_violated(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        services.AddTransient(typeof(IRepository<>), typeof(ConstrainedRepository<>));
        using var provider = Modes.Build(services, mode);

        Assert.Equal(2, Modes.Resolve<IEnumerable<IRepository<Order>>>(provider).Count());
        Assert.Single(Modes.Resolve<IEnumerable<IRepository<string>>>(provider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void GetServices_by_type_returns_objects(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        using var provider = Modes.Build(services, mode);

        Assert.IsType<FooA>(Assert.Single(provider.GetServices(typeof(IFoo))));
    }
}
