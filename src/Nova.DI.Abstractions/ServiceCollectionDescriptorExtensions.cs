namespace Nova.DI;

public static class ServiceCollectionDescriptorExtensions
{
    public static void TryAdd(this IServiceCollection services, ServiceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(descriptor);
        foreach (var existing in services)
        {
            if (existing.ServiceType == descriptor.ServiceType && Equals(existing.ServiceKey, descriptor.ServiceKey) && !existing.IsDecorator)
            {
                return;
            }
        }

        services.Add(descriptor);
    }

    public static void TryAdd(this IServiceCollection services, IEnumerable<ServiceDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        foreach (var descriptor in descriptors)
        {
            services.TryAdd(descriptor);
        }
    }

    public static void TryAddTransient<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TImplementation), ServiceLifetime.Transient));

    public static void TryAddTransient<TService>(this IServiceCollection services)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TService), ServiceLifetime.Transient));

    public static void TryAddTransient(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.TryAdd(ServiceDescriptor.Describe(serviceType, implementationType, ServiceLifetime.Transient));

    public static void TryAddTransient<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Factory(typeof(TService), factory, ServiceLifetime.Transient));

    public static void TryAddScoped<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TImplementation), ServiceLifetime.Scoped));

    public static void TryAddScoped<TService>(this IServiceCollection services)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TService), ServiceLifetime.Scoped));

    public static void TryAddScoped(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.TryAdd(ServiceDescriptor.Describe(serviceType, implementationType, ServiceLifetime.Scoped));

    public static void TryAddScoped<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Factory(typeof(TService), factory, ServiceLifetime.Scoped));

    public static void TryAddSingleton<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TImplementation), ServiceLifetime.Singleton));

    public static void TryAddSingleton<TService>(this IServiceCollection services)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Describe(typeof(TService), typeof(TService), ServiceLifetime.Singleton));

    public static void TryAddSingleton(this IServiceCollection services, Type serviceType, Type implementationType)
        => services.TryAdd(ServiceDescriptor.Describe(serviceType, implementationType, ServiceLifetime.Singleton));

    public static void TryAddSingleton<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Factory(typeof(TService), factory, ServiceLifetime.Singleton));

    public static void TryAddSingleton<TService>(this IServiceCollection services, TService instance)
        where TService : class
        => services.TryAdd(ServiceDescriptor.Instance(typeof(TService), instance));

    public static void TryAddEnumerable(this IServiceCollection services, ServiceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(descriptor);
        var implementation = ImplementationTypeOf(descriptor);
        if (implementation is null || implementation == typeof(object) || implementation == descriptor.ServiceType)
        {
            throw new ArgumentException(
                $"TryAddEnumerable needs a distinguishable implementation type, but '{descriptor}' does not expose one.",
                nameof(descriptor));
        }

        foreach (var existing in services)
        {
            if (existing.ServiceType == descriptor.ServiceType
                && Equals(existing.ServiceKey, descriptor.ServiceKey)
                && !existing.IsDecorator
                && ImplementationTypeOf(existing) == implementation)
            {
                return;
            }
        }

        services.Add(descriptor);
    }

    public static IServiceCollection Replace(this IServiceCollection services, ServiceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(descriptor);
        for (var i = 0; i < services.Count; i++)
        {
            var existing = services[i];
            if (existing.ServiceType == descriptor.ServiceType && Equals(existing.ServiceKey, descriptor.ServiceKey) && !existing.IsDecorator)
            {
                services.RemoveAt(i);
                break;
            }
        }

        services.Add(descriptor);
        return services;
    }

    public static IServiceCollection RemoveAll<TService>(this IServiceCollection services)
        => services.RemoveAll(typeof(TService));

    public static IServiceCollection RemoveAll(this IServiceCollection services, Type serviceType)
        => services.RemoveAllKeyed(serviceType, null);

    public static IServiceCollection RemoveAllKeyed(this IServiceCollection services, Type serviceType, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceType);
        for (var i = services.Count - 1; i >= 0; i--)
        {
            var existing = services[i];
            if (existing.ServiceType == serviceType && Equals(existing.ServiceKey, serviceKey))
            {
                services.RemoveAt(i);
            }
        }

        return services;
    }

    private static Type? ImplementationTypeOf(ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationType is not null)
        {
            return descriptor.ImplementationType;
        }

        if (descriptor.ImplementationInstance is not null)
        {
            return descriptor.ImplementationInstance.GetType();
        }

        var factory = (Delegate?)descriptor.ImplementationFactory ?? descriptor.KeyedImplementationFactory;
        return factory?.GetType().GenericTypeArguments[^1];
    }
}
