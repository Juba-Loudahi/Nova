namespace Nova.DI.Tests;

public sealed class DecoratorTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Decorators_wrap_in_registration_order(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, Greeter>();
        services.Decorate<IGreeter, ExclaimingGreeter>();
        services.Decorate<IGreeter, ShoutingGreeter>();
        using var provider = Modes.Build(services, mode);

        Assert.Equal("HELLO BOB!", Modes.Resolve<IGreeter>(provider).Greet("bob"));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Decorator_inherits_the_lifetime_of_the_decorated_service(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped<IGreeter, Greeter>();
        services.Decorate<IGreeter, ExclaimingGreeter>();
        using var provider = Modes.Build(services, mode);
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var first = Modes.Resolve<IGreeter>(scope1.ServiceProvider);
        Assert.IsType<ExclaimingGreeter>(first);
        Assert.Same(first, scope1.ServiceProvider.GetRequiredService<IGreeter>());
        Assert.NotSame(first, scope2.ServiceProvider.GetRequiredService<IGreeter>());
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Decorator_can_have_other_dependencies(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Counter());
        services.AddSingleton<IGreeter, Greeter>();
        services.Decorate<IGreeter, CountingGreeter>();
        using var provider = Modes.Build(services, mode);

        var greeter = Modes.Resolve<IGreeter>(provider);
        greeter.Greet("a");
        greeter.Greet("b");

        Assert.Equal(2, provider.GetRequiredService<Counter>().Value);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Every_collection_element_is_decorated(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter, Greeter>();
        services.AddSingleton<IGreeter, PoliteGreeter>();
        services.Decorate<IGreeter, ExclaimingGreeter>();
        using var provider = Modes.Build(services, mode);

        var all = provider.GetServices<IGreeter>().ToArray();
        Assert.Equal(["Hello bob!", "Good morning bob!"], all.Select(g => g.Greet("bob")));
        Assert.Same(provider.GetRequiredService<IGreeter>(), all[1]);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Open_generic_decorator(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        services.Decorate(typeof(IRepository<>), typeof(CachingRepository<>));
        using var provider = Modes.Build(services, mode);

        var repository = Assert.IsType<CachingRepository<Order>>(Modes.Resolve<IRepository<Order>>(provider));
        Assert.IsType<Repository<Order>>(repository.Inner);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Decorated_instances_and_factories(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter>(new Greeter());
        services.AddKeyedTransient<IGreeter>("polite", (_, _) => new PoliteGreeter());
        services.Decorate<IGreeter, ExclaimingGreeter>();
        services.DecorateKeyed<IGreeter, ShoutingGreeter>("polite");
        using var provider = Modes.Build(services, mode);

        Assert.Equal("Hello bob!", Modes.Resolve<IGreeter>(provider).Greet("bob"));
        Assert.Same(provider.GetRequiredService<IGreeter>(), provider.GetRequiredService<IGreeter>());
        Assert.Equal("GOOD MORNING BOB", provider.GetRequiredKeyedService<IGreeter>("polite").Greet("bob"));
    }

    [Fact]
    public void Decorators_take_part_in_captive_validation()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedDependency>();
        services.AddSingleton<IGreeter, Greeter>();
        services.Decorate<IGreeter, ScopedAwareGreeter>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        Assert.IsType<CaptiveDependencyException>(Assert.Single(exception.InnerExceptions));
    }

    [Fact]
    public void Decorator_without_the_decorated_parameter_is_rejected()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentException>(() => services.Decorate<IGreeter, Greeter>());
    }

    [Fact]
    public void Dependency_tree_shows_the_decoration_chain()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, Greeter>();
        services.Decorate<IGreeter, ExclaimingGreeter>();
        using var provider = services.BuildServiceProvider();

        var tree = provider.Diagnostics.DescribeDependencyTree(typeof(IGreeter));
        Assert.Equal("ExclaimingGreeter", tree.Implementation);
        Assert.Equal("Greeter", Assert.Single(tree.Dependencies).Implementation);
    }

    public interface IGreeter
    {
        string Greet(string name);
    }

    public sealed class Greeter : IGreeter
    {
        public string Greet(string name) => $"Hello {name}";
    }

    public sealed class PoliteGreeter : IGreeter
    {
        public string Greet(string name) => $"Good morning {name}";
    }

    public sealed class ExclaimingGreeter : IGreeter
    {
        private readonly IGreeter _inner;

        public ExclaimingGreeter(IGreeter inner) => _inner = inner;

        public string Greet(string name) => _inner.Greet(name) + "!";
    }

    public sealed class ShoutingGreeter : IGreeter
    {
        private readonly IGreeter _inner;

        public ShoutingGreeter(IGreeter inner) => _inner = inner;

        public string Greet(string name) => _inner.Greet(name).ToUpperInvariant();
    }

    public sealed class CountingGreeter : IGreeter
    {
        private readonly Counter _counter;
        private readonly IGreeter _inner;

        public CountingGreeter(Counter counter, IGreeter inner)
        {
            _counter = counter;
            _inner = inner;
        }

        public string Greet(string name)
        {
            _counter.Increment();
            return _inner.Greet(name);
        }
    }

    public sealed class ScopedAwareGreeter : IGreeter
    {
        private readonly IGreeter _inner;

        public ScopedAwareGreeter(IGreeter inner, ScopedDependency dependency) => _inner = inner;

        public string Greet(string name) => _inner.Greet(name);
    }

    public sealed class CachingRepository<T> : IRepository<T>
    {
        public CachingRepository(IRepository<T> inner) => Inner = inner;

        public IRepository<T> Inner { get; }

        public Type EntityType => Inner.EntityType;
    }
}
