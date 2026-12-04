namespace Nova.DI;

public sealed class ServiceProviderOptions
{
    public static ServiceProviderOptions Default { get; } = new();

    public static ServiceProviderOptions Strict { get; } = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
        RootDisposableTransients = RootDisposableTransientPolicy.Throw,
    };

    public static ServiceProviderOptions Permissive { get; } = new()
    {
        ValidateOnBuild = false,
        ValidateScopes = false,
    };

    public bool ValidateOnBuild { get; init; } = true;

    public bool ValidateScopes { get; init; } = true;

    public ResolverMode Mode { get; init; } = ResolverMode.Dynamic;

    public int CompilationThreshold { get; init; } = 2;

    public RootDisposableTransientPolicy RootDisposableTransients { get; init; } = RootDisposableTransientPolicy.Track;

    public Func<IKeyedServiceProvider, IKeyedServiceProvider>? ProviderFacade { get; init; }
}
