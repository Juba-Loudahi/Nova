namespace Nova.DI;

public static class ServiceCollectionKeyedExtensions
{
    public static IServiceCollection AddKeyedTransient<TService, TImplementation>(this IServiceCollection services, object? serviceKey)
        where TService : class
        where TImplementation : class, TService
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TImplementation), ServiceLifetime.Transient);

    public static IServiceCollection AddKeyedTransient<TService>(this IServiceCollection services, object? serviceKey)
        where TService : class
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TService), ServiceLifetime.Transient);

    public static IServiceCollection AddKeyedTransient(this IServiceCollection services, Type serviceType, object? serviceKey, Type implementationType)
        => services.AddKeyedType(serviceType, serviceKey, implementationType, ServiceLifetime.Transient);

    public static IServiceCollection AddKeyedTransient<TService>(this IServiceCollection services, object? serviceKey, Func<IServiceProvider, object?, TService> factory)
        where TService : class
        => services.AddKeyedFactory(typeof(TService), serviceKey, factory, ServiceLifetime.Transient);

    public static IServiceCollection AddKeyedScoped<TService, TImplementation>(this IServiceCollection services, object? serviceKey)
        where TService : class
        where TImplementation : class, TService
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TImplementation), ServiceLifetime.Scoped);

    public static IServiceCollection AddKeyedScoped<TService>(this IServiceCollection services, object? serviceKey)
        where TService : class
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TService), ServiceLifetime.Scoped);

    public static IServiceCollection AddKeyedScoped(this IServiceCollection services, Type serviceType, object? serviceKey, Type implementationType)
        => services.AddKeyedType(serviceType, serviceKey, implementationType, ServiceLifetime.Scoped);

    public static IServiceCollection AddKeyedScoped<TService>(this IServiceCollection services, object? serviceKey, Func<IServiceProvider, object?, TService> factory)
        where TService : class
        => services.AddKeyedFactory(typeof(TService), serviceKey, factory, ServiceLifetime.Scoped);

    public static IServiceCollection AddKeyedSingleton<TService, TImplementation>(this IServiceCollection services, object? serviceKey)
        where TService : class
        where TImplementation : class, TService
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TImplementation), ServiceLifetime.Singleton);

    public static IServiceCollection AddKeyedSingleton<TService>(this IServiceCollection services, object? serviceKey)
        where TService : class
        => services.AddKeyedType(typeof(TService), serviceKey, typeof(TService), ServiceLifetime.Singleton);

    public static IServiceCollection AddKeyedSingleton(this IServiceCollection services, Type serviceType, object? serviceKey, Type implementationType)
        => services.AddKeyedType(serviceType, serviceKey, implementationType, ServiceLifetime.Singleton);

    public static IServiceCollection AddKeyedSingleton<TService>(this IServiceCollection services, object? serviceKey, Func<IServiceProvider, object?, TService> factory)
        where TService : class
        => services.AddKeyedFactory(typeof(TService), serviceKey, factory, ServiceLifetime.Singleton);

    public static IServiceCollection AddKeyedSingleton<TService>(this IServiceCollection services, object? serviceKey, TService instance)
        where TService : class
        => services.AddDescriptor(ServiceDescriptor.KeyedInstance(typeof(TService), serviceKey, instance));

    private static IServiceCollection AddKeyedType(this IServiceCollection services, Type serviceType, object? serviceKey, Type implementationType, ServiceLifetime lifetime)
        => services.AddDescriptor(ServiceDescriptor.DescribeKeyed(serviceType, serviceKey, implementationType, lifetime));

    private static IServiceCollection AddKeyedFactory(this IServiceCollection services, Type serviceType, object? serviceKey, Func<IServiceProvider, object?, object?> factory, ServiceLifetime lifetime)
        => services.AddDescriptor(ServiceDescriptor.KeyedFactory(serviceType, serviceKey, factory, lifetime));
}
