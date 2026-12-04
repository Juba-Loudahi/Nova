namespace Nova.DI.Tests;

public sealed class DisposalTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scope_disposes_services_in_reverse_creation_order(ResolverMode mode)
    {
        var log = new DisposalLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddScoped<LoggedFirst>();
        services.AddScoped<LoggedSecond>();
        using var provider = Modes.Build(services, mode);

        using (var scope = provider.CreateScope())
        {
            Modes.Resolve<LoggedSecond>(scope.ServiceProvider);
        }

        Assert.Equal(["Second", "First"], log.Entries);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public async Task Scope_disposes_asynchronously_in_reverse_creation_order(ResolverMode mode)
    {
        var log = new DisposalLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddScoped<LoggedFirst>();
        services.AddScoped<LoggedSecond>();
        await using var provider = Modes.Build(services, mode);

        await using (var scope = provider.CreateScope())
        {
            Modes.Resolve<LoggedSecond>(scope.ServiceProvider);
        }

        Assert.Equal(["Second", "First"], log.Entries);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Registered_instances_are_never_disposed(ResolverMode mode)
    {
        var instance = new Disposable();
        var services = new ServiceCollection();
        services.AddSingleton(instance);
        var provider = Modes.Build(services, mode);
        Modes.Resolve<Disposable>(provider);

        provider.Dispose();

        Assert.False(instance.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Transients_and_scoped_are_disposed_with_their_scope(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<Disposable>();
        services.AddScoped<DualDisposable>();
        using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        var transients = Enumerable.Range(0, 3).Select(_ => scope.ServiceProvider.GetRequiredService<Disposable>()).ToArray();
        var scoped = Modes.Resolve<DualDisposable>(scope.ServiceProvider);

        scope.Dispose();

        Assert.All(transients, t => Assert.True(t.IsDisposed));
        Assert.True(scoped.SyncDisposed);
        Assert.False(scoped.AsyncDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public async Task DisposeAsync_is_preferred_when_available(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<DualDisposable>();
        services.AddScoped<AsyncOnlyDisposable>();
        await using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        var dual = scope.ServiceProvider.GetRequiredService<DualDisposable>();
        var asyncOnly = scope.ServiceProvider.GetRequiredService<AsyncOnlyDisposable>();

        await scope.DisposeAsync();

        Assert.True(dual.AsyncDisposed);
        Assert.False(dual.SyncDisposed);
        Assert.True(asyncOnly.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Async_only_service_and_synchronous_dispose_gives_an_explicit_error(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<AsyncOnlyDisposable>();
        services.AddScoped<Disposable>();
        using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        var disposable = scope.ServiceProvider.GetRequiredService<Disposable>();
        scope.ServiceProvider.GetRequiredService<AsyncOnlyDisposable>();

        var exception = Assert.Throws<InvalidOperationException>(scope.Dispose);

        Assert.Contains("DisposeAsync", exception.Message, StringComparison.Ordinal);
        Assert.True(disposable.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Dispose_is_idempotent(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<Disposable>();
        using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        var disposable = scope.ServiceProvider.GetRequiredService<Disposable>();

        scope.Dispose();
        scope.Dispose();

        Assert.Equal(1, disposable.DisposeCount);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Resolving_from_a_disposed_scope_or_provider_throws(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<IFoo, FooA>();
        var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        scope.Dispose();

        Assert.Throws<ObjectDisposedException>(() => scope.ServiceProvider.GetService<IFoo>());

        provider.Dispose();
        Assert.Throws<ObjectDisposedException>(() => provider.GetService<IFoo>());
        Assert.Throws<ObjectDisposedException>(provider.CreateScope);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void A_failing_dispose_does_not_prevent_the_others(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<Disposable>();
        services.AddScoped<ThrowingDisposable>();
        using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        var disposable = scope.ServiceProvider.GetRequiredService<Disposable>();
        scope.ServiceProvider.GetRequiredService<ThrowingDisposable>();

        var exception = Assert.Throws<InvalidOperationException>(scope.Dispose);

        Assert.Equal("boom", exception.Message);
        Assert.True(disposable.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Several_failures_are_aggregated(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<ThrowingDisposable>();
        using var provider = Modes.Build(services, mode);
        var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ThrowingDisposable>();
        scope.ServiceProvider.GetRequiredService<ThrowingDisposable>();

        var exception = Assert.Throws<AggregateException>(scope.Dispose);
        Assert.Equal(2, exception.InnerExceptions.Count);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Singletons_are_disposed_with_the_provider(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<Disposable>();
        var provider = Modes.Build(services, mode);
        using (var scope = provider.CreateScope())
        {
            Modes.Resolve<Disposable>(scope.ServiceProvider);
        }

        var singleton = provider.GetRequiredService<Disposable>();
        Assert.False(singleton.IsDisposed);

        provider.Dispose();
        Assert.True(singleton.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Singleton_created_from_a_scope_belongs_to_the_root(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<Disposable>();
        using var provider = Modes.Build(services, mode);
        Disposable singleton;
        using (var scope = provider.CreateScope())
        {
            singleton = scope.ServiceProvider.GetRequiredService<Disposable>();
        }

        Assert.False(singleton.IsDisposed);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Factory_result_is_disposed_by_the_container(ResolverMode mode)
    {
        var created = new List<Disposable>();
        var services = new ServiceCollection();
        services.AddTransient(_ =>
        {
            var instance = new Disposable();
            created.Add(instance);
            return instance;
        });
        using var provider = Modes.Build(services, mode);
        using (var scope = provider.CreateScope())
        {
            Modes.Resolve<Disposable>(scope.ServiceProvider);
        }

        Assert.Equal(3, created.Count);
        Assert.All(created, c => Assert.True(c.IsDisposed));
    }

    [Fact]
    public void Scopes_are_flat_and_not_hierarchical()
    {
        var services = new ServiceCollection();
        services.AddScoped<IFoo, FooA>();
        using var provider = services.BuildServiceProvider();
        using var outer = provider.CreateScope();
        using var inner = outer.ServiceProvider.CreateScope();

        Assert.NotSame(outer.ServiceProvider.GetService<IFoo>(), inner.ServiceProvider.GetService<IFoo>());
        outer.Dispose();
        Assert.NotNull(inner.ServiceProvider.GetService<IFoo>());
    }

    [Fact]
    public void Disposing_the_provider_twice_is_safe()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Disposable>();
        var provider = services.BuildServiceProvider();
        var singleton = provider.GetRequiredService<Disposable>();

        provider.Dispose();
        provider.Dispose();

        Assert.Equal(1, singleton.DisposeCount);
    }

    [Fact]
    public void Self_resolution_is_not_tracked_for_disposal()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(object), sp => sp);
        var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
        {
            Assert.Same(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<object>());
        }

        Assert.Same(provider, provider.GetRequiredService<object>());
        provider.Dispose();
        Assert.Equal(0, provider.Diagnostics.GetStatistics().RootDisposableTransients);
    }
}
