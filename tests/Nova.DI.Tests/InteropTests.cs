using Microsoft.Extensions.Hosting;
using Nova.DI.Interop;
using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Tests;

public sealed class InteropTests
{
    [Fact]
    public async Task Generic_host_runs_on_nova()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.UseNovaDI();
        Ms.ServiceCollectionServiceExtensions.AddSingleton<IFoo, FooA>(builder.Services);
        Ms.ServiceCollectionServiceExtensions.AddScoped<IBar, BarWithFoo>(builder.Services);
        Ms.ServiceCollectionHostedServiceExtensions.AddHostedService<CountingWorker>(builder.Services);
        using var host = builder.Build();

        await host.StartAsync();
        var worker = host.Services.GetServices<IHostedService>().OfType<CountingWorker>().Single();
        await worker.Completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await host.StopAsync();

        Assert.Equal(3, worker.Iterations);
        Assert.NotNull(host.Services.GetNovaContainer());
    }

    [Fact]
    public void Microsoft_scope_factory_creates_nova_scopes()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddScoped<IFoo, FooA>(services);
        var provider = NovaServiceProviderFactory.Build(services);

        var factory = (Ms.IServiceScopeFactory)provider.GetService(typeof(Ms.IServiceScopeFactory))!;
        using var scope1 = factory.CreateScope();
        using var scope2 = factory.CreateScope();

        var a = scope1.ServiceProvider.GetService(typeof(IFoo));
        Assert.Same(a, scope1.ServiceProvider.GetService(typeof(IFoo)));
        Assert.NotSame(a, scope2.ServiceProvider.GetService(typeof(IFoo)));
        Assert.IsAssignableFrom<Ms.IKeyedServiceProvider>(scope1.ServiceProvider);
        ((IDisposable)provider).Dispose();
    }

    [Fact]
    public void Microsoft_is_service_is_answered_by_nova()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddSingleton<IFoo, FooA>(services);
        Ms.ServiceCollectionServiceExtensions.AddKeyedSingleton<IBar, Bar>(services, "k");
        var provider = NovaServiceProviderFactory.Build(services);

        var isService = (Ms.IServiceProviderIsKeyedService)provider.GetService(typeof(Ms.IServiceProviderIsService))!;

        Assert.True(isService.IsService(typeof(IFoo)));
        Assert.False(isService.IsService(typeof(IBar)));
        Assert.True(isService.IsKeyedService(typeof(IBar), "k"));
        Assert.True(isService.IsService(typeof(IEnumerable<IBar>)));
    }

    [Fact]
    public void Microsoft_keyed_registrations_are_converted()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddKeyedSingleton<IFoo, FooA>(services, Ms.KeyedService.AnyKey);
        Ms.ServiceCollectionServiceExtensions.AddKeyedTransient<IBar>(services, "x", (_, key) => new Bar());
        var provider = (Ms.IKeyedServiceProvider)NovaServiceProviderFactory.Build(services);

        Assert.IsType<FooA>(provider.GetKeyedService(typeof(IFoo), "anything"));
        Assert.IsType<Bar>(provider.GetRequiredKeyedService(typeof(IBar), "x"));
        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredKeyedService(typeof(IBar), "y"));
        Assert.Equal(typeof(InvalidOperationException), error.GetType());
    }

    [Fact]
    public void Nova_exceptions_are_translated_or_preserved()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddScoped<ScopedDependency>(services);

        var compatible = NovaServiceProviderFactory.Build(services);
        var translated = Assert.Throws<InvalidOperationException>(() => compatible.GetService(typeof(ScopedDependency)));
        Assert.IsType<ScopeValidationException>(translated.InnerException);

        var factory = new NovaServiceProviderFactory(preserveNovaExceptions: true);
        var preserving = factory.CreateServiceProvider(factory.CreateBuilder(services));
        Assert.Throws<ScopeValidationException>(() => preserving.GetService(typeof(ScopedDependency)));
    }

    [Fact]
    public void Container_can_be_configured_with_nova_features()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddTransient<DecoratorTests.IGreeter, DecoratorTests.Greeter>(services);
        var provider = NovaServiceProviderFactory.Build(services, configure: nova => nova.Decorate<DecoratorTests.IGreeter, DecoratorTests.ExclaimingGreeter>());

        Assert.Equal("Hello ann!", ((DecoratorTests.IGreeter)provider.GetService(typeof(DecoratorTests.IGreeter))!).Greet("ann"));
    }

    [Fact]
    public void Lifetimes_are_converted_explicitly()
    {
        Assert.Equal(ServiceLifetime.Singleton, DescriptorConverter.Convert(Ms.ServiceLifetime.Singleton));
        Assert.Equal(ServiceLifetime.Scoped, DescriptorConverter.Convert(Ms.ServiceLifetime.Scoped));
        Assert.Equal(ServiceLifetime.Transient, DescriptorConverter.Convert(Ms.ServiceLifetime.Transient));
        Assert.Throws<ArgumentOutOfRangeException>(() => DescriptorConverter.Convert((Ms.ServiceLifetime)9));
    }

    [Fact]
    public void Invalid_microsoft_configuration_fails_at_build()
    {
        var services = new Ms.ServiceCollection();
        Ms.ServiceCollectionServiceExtensions.AddScoped<ScopedDependency>(services);
        Ms.ServiceCollectionServiceExtensions.AddSingleton<SingletonConsumer>(services);

        var exception = Assert.Throws<AggregateException>(() => NovaServiceProviderFactory.Build(services));
        Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
    }

    public sealed class CountingWorker : BackgroundService
    {
        private readonly Ms.IServiceScopeFactory _scopes;

        public CountingWorker(Ms.IServiceScopeFactory scopes) => _scopes = scopes;

        public int Iterations { get; private set; }

        public TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var seen = new HashSet<IBar>();
            for (var i = 0; i < 3; i++)
            {
                await using var scope = (IAsyncDisposable)_scopes.CreateScope();
                var provider = ((Ms.IServiceScope)scope).ServiceProvider;
                var bar = (IBar)provider.GetService(typeof(IBar))!;
                seen.Add(bar);
                Iterations++;
                await Task.Yield();
            }

            if (seen.Count == 3)
            {
                Completed.SetResult();
            }
        }
    }
}

