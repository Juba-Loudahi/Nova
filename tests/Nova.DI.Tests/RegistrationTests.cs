using Nova.DI.Internal;

namespace Nova.DI.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public void Describe_sets_only_the_implementation_type()
    {
        var descriptor = ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Scoped);

        Assert.Equal(typeof(IFoo), descriptor.ServiceType);
        Assert.Equal(typeof(FooA), descriptor.ImplementationType);
        Assert.Null(descriptor.ImplementationInstance);
        Assert.Null(descriptor.ImplementationFactory);
        Assert.Null(descriptor.KeyedImplementationFactory);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.False(descriptor.IsKeyedService);
    }

    [Fact]
    public void Instance_is_always_a_singleton()
    {
        var instance = new FooA();

        var descriptor = ServiceDescriptor.Instance(typeof(IFoo), instance);

        Assert.Same(instance, descriptor.ImplementationInstance);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Null(descriptor.ImplementationType);
        Assert.Null(descriptor.ImplementationFactory);
    }

    [Fact]
    public void Instance_of_the_wrong_type_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ServiceDescriptor.Instance(typeof(IFoo), new Bar()));
    }

    [Fact]
    public void Factory_sets_only_the_factory()
    {
        var descriptor = ServiceDescriptor.Factory(typeof(IFoo), _ => new FooA(), ServiceLifetime.Transient);

        Assert.NotNull(descriptor.ImplementationFactory);
        Assert.Null(descriptor.ImplementationType);
        Assert.Null(descriptor.ImplementationInstance);
        Assert.True(descriptor.HasFactory);
    }

    [Fact]
    public void Factory_rejects_open_generic_services()
    {
        Assert.Throws<ArgumentException>(() => ServiceDescriptor.Factory(typeof(IRepository<>), _ => new object(), ServiceLifetime.Transient));
    }

    [Fact]
    public void Invalid_lifetime_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), (ServiceLifetime)42));
    }

    [Theory]
    [InlineData(typeof(IFoo), typeof(AbstractFoo))]
    [InlineData(typeof(IFoo), typeof(IFoo))]
    [InlineData(typeof(IFoo), typeof(Bar))]
    [InlineData(typeof(IRepository<>), typeof(Repository<Order>))]
    [InlineData(typeof(IRepository<Order>), typeof(Repository<>))]
    [InlineData(typeof(IRepository<>), typeof(Pair<,>))]
    [InlineData(typeof(IRepository<>), typeof(DerivedRepository<>))]
    public void Invalid_implementations_are_rejected_at_registration(Type service, Type implementation)
    {
        var exception = Assert.Throws<ArgumentException>(() => ServiceDescriptor.Describe(service, implementation, ServiceLifetime.Transient));
        Assert.Equal("implementationType", exception.ParamName);
    }

    [Theory]
    [InlineData(typeof(IRepository<>), typeof(Repository<>))]
    [InlineData(typeof(RepositoryBase<>), typeof(DerivedRepository<>))]
    [InlineData(typeof(IPair<,>), typeof(Pair<,>))]
    [InlineData(typeof(FooA), typeof(FooA))]
    public void Valid_implementations_are_accepted(Type service, Type implementation)
    {
        var descriptor = ServiceDescriptor.Describe(service, implementation, ServiceLifetime.Transient);
        Assert.Equal(implementation, descriptor.ImplementationType);
    }

    [Fact]
    public void ToString_describes_each_kind_of_registration()
    {
        Assert.Equal("IFoo -> type FooA (Scoped)", ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Scoped).ToString());
        Assert.Equal("IFoo -> instance (Singleton)", ServiceDescriptor.Instance(typeof(IFoo), new FooA()).ToString());
        Assert.Equal("IFoo -> factory (Transient)", ServiceDescriptor.Factory(typeof(IFoo), _ => new FooA(), ServiceLifetime.Transient).ToString());
        Assert.Equal("IFoo [key: k] -> type FooA (Singleton)", ServiceDescriptor.DescribeKeyed(typeof(IFoo), "k", typeof(FooA), ServiceLifetime.Singleton).ToString());
        Assert.Equal("IRepository<> -> type Repository<> (Transient)", ServiceDescriptor.Describe(typeof(IRepository<>), typeof(Repository<>), ServiceLifetime.Transient).ToString());
    }

    [Fact]
    public void Collection_preserves_registration_order()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>().AddScoped<IBar, Bar>().AddTransient<IFoo, FooB>();

        Assert.Equal(3, services.Count);
        Assert.Equal([typeof(FooA), typeof(Bar), typeof(FooB)], services.Select(d => d.ImplementationType));
        Assert.Equal(typeof(Bar), services[1].ImplementationType);
    }

    [Fact]
    public void Collection_rejects_null_descriptors()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentNullException>(() => services.Add(null!));
        Assert.Throws<ArgumentNullException>(() => services.Insert(0, null!));
        services.AddSingleton<IFoo, FooA>();
        Assert.Throws<ArgumentNullException>(() => services[0] = null!);
    }

    [Fact]
    public void Collection_is_locked_once_the_container_is_built()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        using var provider = services.BuildServiceProvider();
        var descriptor = ServiceDescriptor.Describe(typeof(IBar), typeof(Bar), ServiceLifetime.Transient);

        Assert.True(services.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => services.Add(descriptor));
        Assert.Throws<InvalidOperationException>(() => services.Insert(0, descriptor));
        Assert.Throws<InvalidOperationException>(() => services[0] = descriptor);
        Assert.Throws<InvalidOperationException>(() => services.Remove(services[0]));
        Assert.Throws<InvalidOperationException>(() => services.RemoveAt(0));
        Assert.Throws<InvalidOperationException>(services.Clear);
        Assert.Single(services);
        Assert.Contains(services[0], services);
        Assert.Equal(0, services.IndexOf(services[0]));
    }

    [Fact]
    public void Container_works_on_a_snapshot_of_a_foreign_collection()
    {
        var services = new ForeignCollection();
        services.Add(ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Singleton));
        using var provider = services.BuildServiceProvider();

        services.Add(ServiceDescriptor.Describe(typeof(IBar), typeof(Bar), ServiceLifetime.Singleton));

        Assert.Null(provider.GetService<IBar>());
        Assert.IsType<FooA>(provider.GetService<IFoo>());
    }

    [Fact]
    public void Every_overload_produces_the_expected_descriptor()
    {
        var instance = new FooA();
        var services = new ServiceCollection();
        services.AddTransient<IFoo, FooA>();
        services.AddTransient<FooB>();
        services.AddTransient(typeof(IBar), typeof(Bar));
        services.AddTransient(typeof(Bar));
        services.AddTransient<IFoo>(_ => new FooA());
        services.AddScoped<IFoo, FooA>();
        services.AddScoped<FooB>();
        services.AddScoped<IFoo>(_ => new FooB());
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo>(instance);
        services.AddSingleton<IFoo>(_ => new FooB());
        services.AddSingleton(typeof(IFoo), instance);

        var lifetimes = services.Select(d => d.Lifetime).ToArray();
        Assert.Equal(
            [
                ServiceLifetime.Transient, ServiceLifetime.Transient, ServiceLifetime.Transient, ServiceLifetime.Transient, ServiceLifetime.Transient,
                ServiceLifetime.Scoped, ServiceLifetime.Scoped, ServiceLifetime.Scoped,
                ServiceLifetime.Singleton, ServiceLifetime.Singleton, ServiceLifetime.Singleton, ServiceLifetime.Singleton,
            ],
            lifetimes);
        Assert.Equal(typeof(FooB), services[1].ServiceType);
        Assert.NotNull(services[4].ImplementationFactory);
        Assert.Same(instance, services[9].ImplementationInstance);
        Assert.NotNull(services[10].ImplementationFactory);
    }

    [Fact]
    public void Lambda_argument_selects_the_factory_overload()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo>(_ => new FooA());
        Assert.NotNull(services[0].ImplementationFactory);
        Assert.Null(services[0].ImplementationInstance);
    }

    [Fact]
    public void TryAdd_does_not_overwrite_an_existing_registration()
    {
        var services = new ServiceCollection();
        services.TryAddSingleton<IFoo, FooA>();
        services.TryAddSingleton<IFoo, FooB>();
        services.TryAddScoped<IBar, Bar>();
        services.TryAddTransient<Bar>();

        Assert.Equal(3, services.Count);
        Assert.Equal(typeof(FooA), services[0].ImplementationType);
    }

    [Fact]
    public void TryAddEnumerable_skips_duplicate_implementations()
    {
        var services = new ServiceCollection();
        services.TryAddEnumerable(ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Singleton));
        services.TryAddEnumerable(ServiceDescriptor.Describe(typeof(IFoo), typeof(FooB), ServiceLifetime.Singleton));
        services.TryAddEnumerable(ServiceDescriptor.Describe(typeof(IFoo), typeof(FooA), ServiceLifetime.Transient));

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void Replace_and_RemoveAll_rewrite_registrations()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFoo, FooA>();
        services.AddSingleton<IFoo, FooB>();
        services.AddKeyedSingleton<IFoo, FooA>("k");

        services.Replace(ServiceDescriptor.Describe(typeof(IFoo), typeof(FooB), ServiceLifetime.Scoped));
        Assert.Equal(3, services.Count);
        Assert.Equal(ServiceLifetime.Scoped, services[^1].Lifetime);

        services.RemoveAll<IFoo>();
        Assert.Single(services);
        Assert.Equal("k", services[0].ServiceKey);
    }

    [Fact]
    public void Extension_methods_reject_null_collections()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddSingleton<IFoo, FooA>());
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).BuildServiceProvider());
    }

    [Fact]
    public void Type_names_are_readable()
    {
        Assert.Equal("IRepository<Order>", TypeNames.Of(typeof(IRepository<Order>)));
        Assert.Equal("IPair<Order, Customer>", TypeNames.Of(typeof(IPair<Order, Customer>)));
        Assert.Equal("IPair<,>", TypeNames.Of(typeof(IPair<,>)));
        Assert.Equal("FooA[]", TypeNames.Of(typeof(FooA[])));
    }

    private sealed class ForeignCollection : List<ServiceDescriptor>, IServiceCollection
    {
    }
}

