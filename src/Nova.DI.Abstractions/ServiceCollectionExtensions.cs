namespace Nova.DI;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTransient<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.AddType(typeof(TService), typeof(TImplementation), ServiceLifetime.Transient);

    public static IServiceCollection AddTransient<TService>(this IServiceCollection services)
        where TService : class
        => services.AddType(typeof(TService), typeof(TService), ServiceLifetime.Transient);

    public static IServiceCollection AddTransient(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.AddType(serviceType, implementationType, ServiceLifetime.Transient);

    public static IServiceCollection AddTransient(this IServiceCollection services, Type serviceType)
        => services.AddType(serviceType, serviceType, ServiceLifetime.Transient);

    public static IServiceCollection AddTransient<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Transient);

    public static IServiceCollection AddTransient<TService, TImplementation>(this IServiceCollection services, Func<IServiceProvider, TImplementation> factory)
        where TService : class
        where TImplementation : class, TService
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Transient);

    public static IServiceCollection AddTransient(this IServiceCollection services, Type serviceType, Func<IServiceProvider, object> factory)
        => services.AddFactory(serviceType, factory, ServiceLifetime.Transient);

    public static IServiceCollection AddScoped<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.AddType(typeof(TService), typeof(TImplementation), ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped<TService>(this IServiceCollection services)
        where TService : class
        => services.AddType(typeof(TService), typeof(TService), ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.AddType(serviceType, implementationType, ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped(this IServiceCollection services, Type serviceType)
        => services.AddType(serviceType, serviceType, ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped<TService, TImplementation>(this IServiceCollection services, Func<IServiceProvider, TImplementation> factory)
        where TService : class
        where TImplementation : class, TService
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Scoped);

    public static IServiceCollection AddScoped(this IServiceCollection services, Type serviceType, Func<IServiceProvider, object> factory)
        => services.AddFactory(serviceType, factory, ServiceLifetime.Scoped);

    public static IServiceCollection AddSingleton<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.AddType(typeof(TService), typeof(TImplementation), ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton<TService>(this IServiceCollection services)
        where TService : class
        => services.AddType(typeof(TService), typeof(TService), ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.AddType(serviceType, implementationType, ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton(this IServiceCollection services, Type serviceType)
        => services.AddType(serviceType, serviceType, ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton<TService, TImplementation>(this IServiceCollection services, Func<IServiceProvider, TImplementation> factory)
        where TService : class
        where TImplementation : class, TService
        => services.AddFactory(typeof(TService), factory, ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton(this IServiceCollection services, Type serviceType, Func<IServiceProvider, object> factory)
        => services.AddFactory(serviceType, factory, ServiceLifetime.Singleton);

    public static IServiceCollection AddSingleton<TService>(this IServiceCollection services, TService instance)
        where TService : class
        => services.AddDescriptor(ServiceDescriptor.Instance(typeof(TService), instance));

    public static IServiceCollection AddSingleton(this IServiceCollection services, Type serviceType, object instance)
        => services.AddDescriptor(ServiceDescriptor.Instance(serviceType, instance));

    public static IServiceCollection Add(this IServiceCollection services, ServiceDescriptor descriptor)
        => services.AddDescriptor(descriptor);

    public static IServiceCollection Add(this IServiceCollection services, IEnumerable<ServiceDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        foreach (var descriptor in descriptors)
        {
            services.AddDescriptor(descriptor);
        }

        return services;
    }

    internal static IServiceCollection AddDescriptor(this IServiceCollection services, ServiceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(descriptor);
        services.Add(descriptor);
        return services;
    }

    private static IServiceCollection AddType(this IServiceCollection services, Type serviceType, Type implementationType, ServiceLifetime lifetime)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddDescriptor(ServiceDescriptor.Describe(serviceType, implementationType, lifetime));
    }

    private static IServiceCollection AddFactory(this IServiceCollection services, Type serviceType, Func<IServiceProvider, object?> factory, ServiceLifetime lifetime)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddDescriptor(ServiceDescriptor.Factory(serviceType, factory, lifetime));
    }
}
