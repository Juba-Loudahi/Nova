using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Comparison;

public enum Lifetime
{
    Singleton,
    Scoped,
    Transient,
}

public sealed class Registrations
{
    private readonly List<Action<Ms.IServiceCollection>> _microsoft = [];
    private readonly List<Action<IServiceCollection>> _nova = [];

    public bool UsesNovaOnlyFeatures { get; private set; }

    public int Count => _nova.Count;

    public Registrations Add(Type service, Type implementation, Lifetime lifetime)
    {
        _microsoft.Add(s => s.Add(new Ms.ServiceDescriptor(service, implementation, ToMicrosoft(lifetime))));
        _nova.Add(s => s.Add(ServiceDescriptor.Describe(service, implementation, ToNova(lifetime))));
        return this;
    }

    public Registrations Singleton<TService, TImplementation>()
        where TImplementation : TService
        => Add(typeof(TService), typeof(TImplementation), Lifetime.Singleton);

    public Registrations Scoped<TService, TImplementation>()
        where TImplementation : TService
        => Add(typeof(TService), typeof(TImplementation), Lifetime.Scoped);

    public Registrations Transient<TService, TImplementation>()
        where TImplementation : TService
        => Add(typeof(TService), typeof(TImplementation), Lifetime.Transient);

    public Registrations Singleton<TService>() => Add(typeof(TService), typeof(TService), Lifetime.Singleton);

    public Registrations Scoped<TService>() => Add(typeof(TService), typeof(TService), Lifetime.Scoped);

    public Registrations Transient<TService>() => Add(typeof(TService), typeof(TService), Lifetime.Transient);

    public Registrations Factory(Type service, Lifetime lifetime, Func<IServiceProvider, object> factory)
    {
        _microsoft.Add(s => s.Add(new Ms.ServiceDescriptor(service, factory, ToMicrosoft(lifetime))));
        _nova.Add(s => s.Add(ServiceDescriptor.Factory(service, factory, ToNova(lifetime))));
        return this;
    }

    public Registrations Keyed(Type service, object key, Type implementation, Lifetime lifetime)
    {
        _microsoft.Add(s => s.Add(new Ms.ServiceDescriptor(service, key, implementation, ToMicrosoft(lifetime))));
        _nova.Add(s => s.Add(ServiceDescriptor.DescribeKeyed(service, key, implementation, ToNova(lifetime))));
        return this;
    }

    public Registrations Decorate(Type service, Type decorator)
    {
        UsesNovaOnlyFeatures = true;
        _microsoft.Add(_ => throw new NotSupportedException("Microsoft.Extensions.DependencyInjection has no built-in decorator support."));
        _nova.Add(s => s.Decorate(service, decorator));
        return this;
    }

    public Ms.ServiceCollection ToMicrosoft()
    {
        var services = new Ms.ServiceCollection();
        foreach (var registration in _microsoft)
        {
            registration(services);
        }

        return services;
    }

    public ServiceCollection ToNova()
    {
        var services = new ServiceCollection();
        foreach (var registration in _nova)
        {
            registration(services);
        }

        return services;
    }

    private static Ms.ServiceLifetime ToMicrosoft(Lifetime lifetime) => lifetime switch
    {
        Lifetime.Singleton => Ms.ServiceLifetime.Singleton,
        Lifetime.Scoped => Ms.ServiceLifetime.Scoped,
        _ => Ms.ServiceLifetime.Transient,
    };

    private static ServiceLifetime ToNova(Lifetime lifetime) => lifetime switch
    {
        Lifetime.Singleton => ServiceLifetime.Singleton,
        Lifetime.Scoped => ServiceLifetime.Scoped,
        _ => ServiceLifetime.Transient,
    };
}
