using Nova.DI.Internal;

namespace Nova.DI.Tests;

public sealed class ConstructorSelectionTests
{
    private static ConstructorSelector Selector(params Type[] known)
        => new(t => known.Contains(t));

    [Fact]
    public void No_public_constructor_is_an_error()
    {
        var exception = Assert.Throws<ResolutionException>(() => Selector().Select(typeof(NoPublicConstructor)));
        Assert.Contains("no public", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Single_constructor_is_returned_even_if_not_satisfiable()
    {
        var constructor = Selector().Select(typeof(BarWithFoo));
        Assert.Single(constructor.GetParameters());
    }

    [Fact]
    public void Longest_satisfiable_constructor_wins()
    {
        Assert.Equal(2, Selector(typeof(IFoo), typeof(IBar)).Select(typeof(MultipleConstructors)).GetParameters().Length);
        Assert.Single(Selector(typeof(IFoo)).Select(typeof(MultipleConstructors)).GetParameters());
        Assert.Empty(Selector().Select(typeof(MultipleConstructors)).GetParameters());
    }

    [Fact]
    public void Same_length_constructors_that_are_both_satisfiable_are_ambiguous()
    {
        var exception = Assert.Throws<ResolutionException>(() => Selector(typeof(IFoo), typeof(IBar)).Select(typeof(AmbiguousConstructors)));
        Assert.Contains("InjectionConstructor", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Same_length_constructors_with_one_satisfiable_are_fine()
    {
        var constructor = Selector(typeof(IBar)).Select(typeof(AmbiguousConstructors));
        Assert.Equal(typeof(IBar), constructor.GetParameters()[0].ParameterType);
    }

    [Fact]
    public void Nothing_satisfiable_is_an_error()
    {
        Assert.Throws<ResolutionException>(() => Selector().Select(typeof(AmbiguousConstructors)));
    }

    [Fact]
    public void Marked_constructor_wins()
    {
        var constructor = Selector(typeof(IFoo), typeof(IBar)).Select(typeof(MarkedConstructor));
        Assert.Single(constructor.GetParameters());
    }

    [Fact]
    public void Two_marked_constructors_are_an_error()
    {
        Assert.Throws<ResolutionException>(() => Selector(typeof(IFoo), typeof(IBar)).Select(typeof(DoublyMarkedConstructor)));
    }

    [Fact]
    public void Default_value_makes_a_constructor_satisfiable()
    {
        var constructor = Selector().Select(typeof(DefaultValueChoice));
        Assert.Equal(2, constructor.GetParameters().Length);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Container_uses_the_longest_satisfiable_constructor(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddTransient<MultipleConstructors>();
        using var provider = Modes.Build(services, mode);

        Assert.Equal("foo", Modes.Resolve<MultipleConstructors>(provider).Used);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Container_honours_the_injection_constructor_attribute(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IBar, Bar>();
        services.AddTransient<MarkedConstructor>();
        using var provider = Modes.Build(services, mode);

        Assert.Equal("marked", Modes.Resolve<MarkedConstructor>(provider).Used);
    }

    [Fact]
    public void Subset_constructor_is_not_ambiguous()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IBar, Bar>();
        services.AddTransient<MultipleConstructors>();
        using var provider = services.BuildServiceProvider();

        Assert.Equal("foo+bar", provider.GetRequiredService<MultipleConstructors>().Used);
    }

    [Fact]
    public void Ambiguity_is_reported_at_build()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IBar, Bar>();
        services.AddTransient<AmbiguousConstructors>();

        var exception = Assert.Throws<AggregateException>(() => services.BuildServiceProvider());
        Assert.IsType<ResolutionException>(Assert.Single(exception.InnerExceptions));
    }

    public sealed class DefaultValueChoice
    {
        public DefaultValueChoice()
        {
        }

        public DefaultValueChoice(IFoo? foo = null, int retries = 3)
        {
            Foo = foo;
            Retries = retries;
        }

        public IFoo? Foo { get; }

        public int Retries { get; }
    }
}
