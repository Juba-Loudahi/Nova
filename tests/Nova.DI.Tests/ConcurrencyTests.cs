using System.Collections.Concurrent;

namespace Nova.DI.Tests;

public sealed class ConcurrencyTests
{
    private const int ThreadCount = 32;

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Singleton_is_created_exactly_once_under_contention(ResolverMode mode)
    {
        var created = 0;
        var services = new ServiceCollection();
        services.AddSingleton(_ =>
        {
            Interlocked.Increment(ref created);
            Thread.Sleep(5);
            return new Marker();
        });
        using var provider = Modes.Build(services, mode);

        var results = Race(() => provider.GetRequiredService<Marker>());

        Assert.Equal(1, created);
        Assert.Single(results.Distinct());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Constructed_singleton_is_created_exactly_once_under_contention(ResolverMode mode)
    {
        var counter = new Counter();
        var services = new ServiceCollection();
        services.AddSingleton(counter);
        services.AddSingleton<SlowSingleton>();
        using var provider = Modes.Build(services, mode);

        var results = Race(() => provider.GetRequiredService<SlowSingleton>());

        Assert.Equal(1, counter.Value);
        Assert.Single(results.Distinct());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Scoped_is_created_once_when_a_scope_is_shared_between_threads(ResolverMode mode)
    {
        var counter = new Counter();
        var services = new ServiceCollection();
        services.AddSingleton(counter);
        services.AddScoped<SlowSingleton>();
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        var results = Race(() => scope.ServiceProvider.GetRequiredService<SlowSingleton>());

        Assert.Equal(1, counter.Value);
        Assert.Single(results.Distinct());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public async Task Thousands_of_parallel_resolutions_succeed(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddScoped<IBar, BarWithFoo>();
        services.AddTransient<IBaz, Baz>();
        services.AddTransient<Disposable>();
        await using var provider = Modes.Build(services, mode);

        var failures = 0;
        await Parallel.ForAsync(0, 4000, async (i, _) =>
        {
            try
            {
                await using var scope = provider.CreateScope();
                var baz = (Baz)scope.ServiceProvider.GetRequiredService<IBaz>();
                var again = (Baz)scope.ServiceProvider.GetRequiredService<IBaz>();
                scope.ServiceProvider.GetRequiredService<Disposable>();
                if (!ReferenceEquals(baz.Bar, again.Bar) || !ReferenceEquals(baz.Foo, provider.GetRequiredService<IFoo>()))
                {
                    Interlocked.Increment(ref failures);
                }
            }
            catch (Exception)
            {
                Interlocked.Increment(ref failures);
                throw;
            }
        });

        Assert.Equal(0, failures);
        Assert.Equal(4000, provider.Diagnostics.GetStatistics().ScopesDisposed);
    }

    [Fact]
    public async Task Dynamic_engine_converges_to_compiled_code_under_load()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddTransient<IBar, BarWithFoo>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { Mode = ResolverMode.Dynamic, CompilationThreshold = 2 });

        await Parallel.ForAsync(0, 200, (_, _) =>
        {
            Assert.NotNull(provider.GetService<IBar>());
            return ValueTask.CompletedTask;
        });

        await WaitUntilAsync(() => provider.Diagnostics.GetStatistics().CompiledServiceTypes == 1);
        Assert.Same(provider.GetRequiredService<IFoo>(), ((BarWithFoo)provider.GetRequiredService<IBar>()).Foo);
    }

    [Fact]
    public void Disposing_a_scope_while_resolving_never_loses_a_disposable()
    {
        var services = new ServiceCollection();
        services.AddTransient<Disposable>();
        using var provider = services.BuildServiceProvider();

        for (var iteration = 0; iteration < 50; iteration++)
        {
            var scope = provider.CreateScope();
            var produced = new ConcurrentBag<Disposable>();
            using var start = new ManualResetEventSlim();
            var worker = new Thread(() =>
            {
                start.Wait();
                for (var i = 0; i < 200; i++)
                {
                    try
                    {
                        produced.Add(scope.ServiceProvider.GetRequiredService<Disposable>());
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                }
            });
            worker.Start();
            start.Set();
            Thread.Sleep(1);
            scope.Dispose();
            worker.Join();

            Assert.All(produced, d => Assert.True(d.IsDisposed));
        }
    }

    internal static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(25);
        }

        Assert.True(condition());
    }

    private static T[] Race<T>(Func<T> action)
    {
        var results = new ConcurrentBag<T>();
        var errors = new ConcurrentBag<Exception>();
        using var start = new ManualResetEventSlim();
        var threads = Enumerable.Range(0, ThreadCount).Select(_ => new Thread(() =>
        {
            start.Wait();
            try
            {
                results.Add(action());
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        })).ToArray();

        foreach (var thread in threads)
        {
            thread.Start();
        }

        start.Set();
        foreach (var thread in threads)
        {
            thread.Join();
        }

        Assert.Empty(errors);
        Assert.Equal(ThreadCount, results.Count);
        return [.. results];
    }

    public sealed class SlowSingleton
    {
        public SlowSingleton(Counter counter)
        {
            counter.Increment();
            Thread.Sleep(5);
        }
    }
}
