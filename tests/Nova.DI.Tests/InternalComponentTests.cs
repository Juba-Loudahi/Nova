using System.Reflection;
using Nova.DI.Internal;

namespace Nova.DI.Tests;

public sealed class InternalComponentTests
{
    private static ServiceCacheKey Key(Type type, int index = 0) => new(new ServiceIdentifier(type), index);

    [Fact]
    public void Chain_detects_a_cycle_and_reports_it()
    {
        var chain = new CallSiteChain();
        chain.Enter(Key(typeof(IFoo)), typeof(FooA));
        chain.Enter(Key(typeof(IBar)), typeof(Bar));

        var exception = Assert.Throws<CircularDependencyException>(() => chain.Enter(Key(typeof(IFoo)), typeof(FooA)));
        Assert.Equal([typeof(IFoo), typeof(IBar), typeof(IFoo)], exception.Path);
    }

    [Fact]
    public void Chain_allows_reentry_after_exit()
    {
        var chain = new CallSiteChain();
        chain.Enter(Key(typeof(IFoo)), typeof(FooA));
        chain.Exit(Key(typeof(IFoo)));
        chain.Enter(Key(typeof(IFoo)), typeof(FooA));
        Assert.Equal(1, chain.Depth);
    }

    [Fact]
    public void Chain_distinguishes_descriptors_of_the_same_type()
    {
        var chain = new CallSiteChain();
        chain.Enter(Key(typeof(IFoo), 0), typeof(FooA));
        chain.Enter(Key(typeof(IFoo), 1), typeof(FooB));
        Assert.Equal(2, chain.Depth);
    }

    [Fact]
    public void Chain_describes_its_path()
    {
        var chain = new CallSiteChain();
        Assert.Equal("(root)", chain.DescribePath());
        chain.Enter(Key(typeof(IFoo)), typeof(FooA));
        chain.Enter(Key(typeof(FooB)), typeof(FooB));
        Assert.Equal("IFoo(FooA) -> FooB", chain.DescribePath());
    }

    [Fact]
    public void Default_values_are_normalised()
    {
        var parameters = typeof(OptionalParameters).GetConstructors()[0].GetParameters();

        Assert.True(ParameterDefaultValue.TryGet(parameters[0], out var number));
        Assert.Equal(5, number);
        Assert.True(ParameterDefaultValue.TryGet(parameters[1], out var token));
        Assert.Equal(CancellationToken.None, token);
        Assert.True(ParameterDefaultValue.TryGet(parameters[2], out var nullable));
        Assert.Null(nullable);
        Assert.True(ParameterDefaultValue.TryGet(parameters[3], out var text));
        Assert.Null(text);
        Assert.True(ParameterDefaultValue.TryGet(parameters[4], out var color));
        Assert.Equal(Color.Green, color);
        Assert.IsType<Color>(color);
    }

    [Fact]
    public void Parameter_without_default_value_is_reported()
    {
        var parameter = typeof(BarWithFoo).GetConstructors()[0].GetParameters()[0];
        Assert.False(ParameterDefaultValue.TryGet(parameter, out var value));
        Assert.Null(value);
    }

    [Fact]
    public void Service_identifier_equality()
    {
        Assert.Equal(new ServiceIdentifier(typeof(IFoo)), new ServiceIdentifier(typeof(IFoo)));
        Assert.Equal(new ServiceIdentifier(typeof(IFoo), "k"), new ServiceIdentifier(typeof(IFoo), "k"));
        Assert.NotEqual(new ServiceIdentifier(typeof(IFoo), "k"), new ServiceIdentifier(typeof(IFoo)));
        Assert.NotEqual(new ServiceIdentifier(typeof(IFoo)), new ServiceIdentifier(typeof(IBar)));
        Assert.True(new ServiceIdentifier(typeof(IFoo)) == new ServiceIdentifier(typeof(IFoo)));
        Assert.True(new ServiceIdentifier(typeof(IFoo)) != new ServiceIdentifier(typeof(IBar)));
        Assert.Equal(new ServiceIdentifier(typeof(IFoo), "k").GetHashCode(), new ServiceIdentifier(typeof(IFoo), "k").GetHashCode());
        Assert.False(new ServiceIdentifier(typeof(IFoo)).Equals((object)"IFoo"));
        Assert.Equal("IFoo[k]", new ServiceIdentifier(typeof(IFoo), "k").ToString());
    }

    [Fact]
    public void Result_cache_translates_lifetimes()
    {
        var key = Key(typeof(IFoo));
        Assert.Equal(CacheLocation.Root, ResultCache.For(ServiceLifetime.Singleton, key, typeof(FooA)).Location);
        Assert.Equal(CacheLocation.Scope, ResultCache.For(ServiceLifetime.Scoped, key, typeof(FooA)).Location);
        Assert.Equal(CacheLocation.None, ResultCache.For(ServiceLifetime.Transient, key, typeof(FooA)).Location);
        Assert.Equal(CacheLocation.Dispose, ResultCache.For(ServiceLifetime.Transient, key, typeof(Disposable)).Location);
        Assert.Equal(CacheLocation.Dispose, ResultCache.For(ServiceLifetime.Transient, key, typeof(AsyncOnlyDisposable)).Location);
        Assert.Equal(CacheLocation.Dispose, ResultCache.For(ServiceLifetime.Transient, key, null).Location);
        Assert.Throws<ArgumentOutOfRangeException>(() => ResultCache.For((ServiceLifetime)7, key, null));
    }

    [Fact]
    public void Factory_returns_null_for_unknown_types_and_reuses_plans()
    {
        var factory = new CallSiteFactory(
        [
            ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Singleton),
            ServiceDescriptor.Describe(typeof(IFoo), typeof(FooB), ServiceLifetime.Singleton),
        ]);

        Assert.Null(factory.GetCallSite(new ServiceIdentifier(typeof(IBar)), new CallSiteChain()));
        var first = factory.GetCallSite(new ServiceIdentifier(typeof(IFoo)), new CallSiteChain());
        var second = factory.GetCallSite(new ServiceIdentifier(typeof(IFoo)), new CallSiteChain());
        Assert.Same(first, second);
        Assert.Equal(typeof(FooB), first!.ImplementationType);
        var empty = Assert.IsType<EnumerableCallSite>(factory.GetCallSite(new ServiceIdentifier(typeof(IEnumerable<IBar>)), new CallSiteChain()));
        Assert.Empty(empty.Items);
    }

    [Fact]
    public void Factory_uses_a_constant_for_a_missing_optional_parameter()
    {
        var factory = new CallSiteFactory([ServiceDescriptor.Describe(typeof(OptionalParameters), typeof(OptionalParameters), ServiceLifetime.Transient)]);
        var plan = Assert.IsType<ConstructorCallSite>(factory.GetCallSite(new ServiceIdentifier(typeof(OptionalParameters)), new CallSiteChain()));
        Assert.All(plan.ParameterCallSites, p => Assert.IsType<ConstantCallSite>(p));
    }

    [Fact]
    public void Validator_returns_the_scoped_dependency()
    {
        var factory = new CallSiteFactory(
        [
            ServiceDescriptor.Describe(typeof(ScopedDependency), typeof(ScopedDependency), ServiceLifetime.Scoped),
            ServiceDescriptor.Describe(typeof(TransientMiddle), typeof(TransientMiddle), ServiceLifetime.Transient),
            ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Transient),
        ]);
        var validator = new CallSiteValidator();

        Assert.Equal(typeof(ScopedDependency), validator.Validate(factory.GetCallSite(new ServiceIdentifier(typeof(TransientMiddle)), new CallSiteChain())!));
        Assert.Null(validator.Validate(factory.GetCallSite(new ServiceIdentifier(typeof(IFoo)), new CallSiteChain())!));
    }

    [Fact]
    public void Type_guard_accepts_generic_base_classes()
    {
        TypeGuard.EnsureValidImplementation(typeof(RepositoryBase<>), typeof(DerivedRepository<>));
        Assert.Throws<ArgumentException>(() => TypeGuard.EnsureValidImplementation(typeof(RepositoryBase<>), typeof(Repository<>)));
    }

    [Fact]
    public void Internal_methods_used_by_generated_code_have_unique_names()
    {
        var methods = typeof(ServiceScope).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.Single(methods, m => m.Name == nameof(ServiceScope.ResolveCached));
        Assert.Single(methods, m => m.Name == nameof(ServiceScope.ResolveCachedGuarded));
        Assert.Single(methods, m => m.Name == nameof(ServiceScope.CaptureDisposableTransient));
    }
}
