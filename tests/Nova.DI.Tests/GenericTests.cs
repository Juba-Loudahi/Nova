namespace Nova.DI.Tests;

public sealed class GenericTests
{
    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Open_generic_is_closed_with_the_requested_arguments(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        using var provider = Modes.Build(services, mode);

        var repository = Modes.Resolve<IRepository<Order>>(provider);
        Assert.IsType<Repository<Order>>(repository);
        Assert.Equal(typeof(Order), repository.EntityType);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Each_closed_type_gets_its_own_singleton(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(IRepository<>), typeof(Repository<>));
        using var provider = Modes.Build(services, mode);

        var orders = Modes.Resolve<IRepository<Order>>(provider);
        var customers = Modes.Resolve<IRepository<Customer>>(provider);

        Assert.Same(orders, provider.GetRequiredService<IRepository<Order>>());
        Assert.NotSame((object)orders, customers);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Exact_registration_wins_over_open_generic(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient<IRepository<Order>, SpecialOrderRepository>();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        using var provider = Modes.Build(services, mode);

        Assert.IsType<SpecialOrderRepository>(Modes.Resolve<IRepository<Order>>(provider));
        Assert.IsType<Repository<Customer>>(Modes.Resolve<IRepository<Customer>>(provider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Violated_constraint_gives_a_clear_error_in_direct_resolution(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(ConstrainedRepository<>));
        using var provider = Modes.Build(services, mode);

        Assert.IsType<ConstrainedRepository<Order>>(provider.GetRequiredService<IRepository<Order>>());
        var exception = Assert.Throws<ResolutionException>(() => provider.GetService<IRepository<string>>());
        Assert.Contains("constraints", exception.Message, StringComparison.Ordinal);
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Generic_with_two_parameters_and_abstract_base(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddScoped(typeof(IPair<,>), typeof(Pair<,>));
        services.AddScoped(typeof(RepositoryBase<>), typeof(DerivedRepository<>));
        using var provider = Modes.Build(services, mode);
        using var scope = provider.CreateScope();

        Assert.IsType<Pair<Order, Customer>>(Modes.Resolve<IPair<Order, Customer>>(scope.ServiceProvider));
        Assert.IsType<DerivedRepository<Order>>(Modes.Resolve<RepositoryBase<Order>>(scope.ServiceProvider));
    }

    [Theory]
    [MemberData(nameof(Modes.All), MemberType = typeof(Modes))]
    public void Generic_service_can_depend_on_other_services(ResolverMode mode)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddTransient(typeof(IRepository<>), typeof(RepositoryWithDependency<>));
        using var provider = Modes.Build(services, mode);

        var repository = (RepositoryWithDependency<Order>)Modes.Resolve<IRepository<Order>>(provider);
        Assert.Same(provider.GetRequiredService<IFoo>(), repository.Foo);
    }

    [Fact]
    public void IsService_understands_open_generics_and_collections()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IRepository<>), typeof(Repository<>));
        using var provider = services.BuildServiceProvider();

        Assert.True(provider.IsService(typeof(IRepository<Order>)));
        Assert.True(provider.IsService(typeof(IEnumerable<IBar>)));
        Assert.True(provider.IsService(typeof(IServiceProvider)));
        Assert.False(provider.IsService(typeof(IRepository<>)));
        Assert.False(provider.IsService(typeof(IBar)));
    }

    public sealed class RepositoryWithDependency<T> : IRepository<T>
    {
        public RepositoryWithDependency(IFoo foo) => Foo = foo;

        public IFoo Foo { get; }

        public Type EntityType => typeof(T);
    }
}
