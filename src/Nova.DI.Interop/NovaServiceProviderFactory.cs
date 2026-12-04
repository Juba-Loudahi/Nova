using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Interop;

public sealed class NovaServiceProviderFactory : Ms.IServiceProviderFactory<IServiceCollection>
{
    private readonly ServiceProviderOptions _options;
    private readonly Action<IServiceCollection>? _configure;

    public NovaServiceProviderFactory(ServiceProviderOptions? options = null, Action<IServiceCollection>? configure = null, bool preserveNovaExceptions = false)
    {
        _options = WithFacade(options ?? ServiceProviderOptions.Default, preserveNovaExceptions);
        _configure = configure;
    }

    public static IServiceProvider Build(Ms.IServiceCollection services, ServiceProviderOptions? options = null, Action<IServiceCollection>? configure = null)
    {
        var factory = new NovaServiceProviderFactory(options, configure);
        return factory.CreateServiceProvider(factory.CreateBuilder(services));
    }

    public IServiceCollection CreateBuilder(Ms.IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var collection = new ServiceCollection();
        foreach (var descriptor in services)
        {
            collection.Add(DescriptorConverter.Convert(descriptor));
        }

        collection.AddSingleton<Ms.IServiceScopeFactory>(static provider => new MsScopeFactory(provider.GetRequiredService<IServiceScopeFactory>()));
        collection.AddSingleton<Ms.IServiceProviderIsKeyedService>(static provider => new MsIsService((ServiceProvider)provider.GetRequiredService<IServiceProviderIsKeyedService>()));
        collection.AddSingleton<Ms.IServiceProviderIsService>(static provider => provider.GetRequiredService<Ms.IServiceProviderIsKeyedService>());
        _configure?.Invoke(collection);
        return collection;
    }

    public IServiceProvider CreateServiceProvider(IServiceCollection containerBuilder)
    {
        ArgumentNullException.ThrowIfNull(containerBuilder);
        return containerBuilder.BuildServiceProvider(_options).RootServiceProvider;
    }

    private static ServiceProviderOptions WithFacade(ServiceProviderOptions options, bool preserveNovaExceptions)
    {
        var userFacade = options.ProviderFacade;
        return new()
        {
            ValidateOnBuild = options.ValidateOnBuild,
            ValidateScopes = options.ValidateScopes,
            Mode = options.Mode,
            CompilationThreshold = options.CompilationThreshold,
            RootDisposableTransients = options.RootDisposableTransients,
            ProviderFacade = userFacade is null
                ? scope => new MsServiceProvider(scope, preserveNovaExceptions)
                : scope => new MsServiceProvider(userFacade(scope), preserveNovaExceptions),
        };
    }
}
