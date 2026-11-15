namespace Nova.DI;

public static class ServiceProviderExtensions
{
    public static T? GetService<T>(this IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return (T?)provider.GetService(typeof(T));
    }

    public static object GetRequiredService(this IServiceProvider provider, Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(serviceType);
        return provider.GetService(serviceType) ?? throw ResolutionException.NotRegistered(serviceType);
    }

    public static T GetRequiredService<T>(this IServiceProvider provider)
        where T : notnull
        => (T)provider.GetRequiredService(typeof(T));

    public static IEnumerable<T> GetServices<T>(this IServiceProvider provider)
        => provider.GetRequiredService<IEnumerable<T>>();

    public static IEnumerable<object?> GetServices(this IServiceProvider provider, Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        return (IEnumerable<object?>)provider.GetRequiredService(typeof(IEnumerable<>).MakeGenericType(serviceType));
    }

    public static IServiceScope CreateScope(this IServiceProvider provider)
        => provider.GetRequiredService<IServiceScopeFactory>().CreateScope();

    public static object? GetKeyedService(this IServiceProvider provider, Type serviceType, object? serviceKey)
        => AsKeyed(provider).GetKeyedService(serviceType, serviceKey);

    public static T? GetKeyedService<T>(this IServiceProvider provider, object? serviceKey)
        => (T?)AsKeyed(provider).GetKeyedService(typeof(T), serviceKey);

    public static object GetRequiredKeyedService(this IServiceProvider provider, Type serviceType, object? serviceKey)
        => AsKeyed(provider).GetRequiredKeyedService(serviceType, serviceKey);

    public static T GetRequiredKeyedService<T>(this IServiceProvider provider, object? serviceKey)
        where T : notnull
        => (T)AsKeyed(provider).GetRequiredKeyedService(typeof(T), serviceKey);

    public static IEnumerable<T> GetKeyedServices<T>(this IServiceProvider provider, object? serviceKey)
        => (IEnumerable<T>)AsKeyed(provider).GetRequiredKeyedService(typeof(IEnumerable<T>), serviceKey);

    private static IKeyedServiceProvider AsKeyed(IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return provider as IKeyedServiceProvider
            ?? throw new InvalidOperationException($"The provider '{provider.GetType().Name}' does not support keyed services.");
    }
}
