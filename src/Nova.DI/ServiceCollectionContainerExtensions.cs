namespace Nova.DI;

public static class ServiceCollectionContainerExtensions
{
    public static ServiceProvider BuildServiceProvider(this IServiceCollection services, ServiceProviderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var snapshot = services.ToArray();
        if (services is ServiceCollection collection)
        {
            collection.MakeReadOnly();
        }

        return new ServiceProvider(snapshot, options ?? ServiceProviderOptions.Default);
    }

    public static ServiceProvider BuildServiceProvider(this IServiceCollection services, Action<ServiceProviderOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ServiceProviderOptionsBuilder();
        configure(builder);
        return services.BuildServiceProvider(builder.Build());
    }
}

public sealed class ServiceProviderOptionsBuilder
{
    private ServiceProviderOptions _options = new();

    public ServiceProviderOptionsBuilder ValidateOnBuild(bool enabled = true)
    {
        _options = Copy(_options, validateOnBuild: enabled);
        return this;
    }

    public ServiceProviderOptionsBuilder ValidateScopes(bool enabled = true)
    {
        _options = Copy(_options, validateScopes: enabled);
        return this;
    }

    public ServiceProviderOptionsBuilder UseMode(ResolverMode mode, int compilationThreshold = 2)
    {
        _options = Copy(_options, mode: mode, threshold: compilationThreshold);
        return this;
    }

    public ServiceProviderOptionsBuilder OnRootDisposableTransient(RootDisposableTransientPolicy policy)
    {
        _options = Copy(_options, policy: policy);
        return this;
    }

    public ServiceProviderOptions Build() => _options;

    private static ServiceProviderOptions Copy(
        ServiceProviderOptions source,
        bool? validateOnBuild = null,
        bool? validateScopes = null,
        ResolverMode? mode = null,
        int? threshold = null,
        RootDisposableTransientPolicy? policy = null)
        => new()
        {
            ValidateOnBuild = validateOnBuild ?? source.ValidateOnBuild,
            ValidateScopes = validateScopes ?? source.ValidateScopes,
            Mode = mode ?? source.Mode,
            CompilationThreshold = threshold ?? source.CompilationThreshold,
            RootDisposableTransients = policy ?? source.RootDisposableTransients,
            ProviderFacade = source.ProviderFacade,
        };
}
