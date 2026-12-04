using Microsoft.Extensions.Hosting;

namespace Nova.DI.Interop;

public static class NovaHostingExtensions
{
    public static IHostBuilder UseNovaDI(this IHostBuilder builder, ServiceProviderOptions? options = null, Action<IServiceCollection>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseServiceProviderFactory(new NovaServiceProviderFactory(options, configure));
    }

    public static TBuilder UseNovaDI<TBuilder>(this TBuilder builder, ServiceProviderOptions? options = null, Action<IServiceCollection>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ConfigureContainer(new NovaServiceProviderFactory(options), configure);
        return builder;
    }

    public static ServiceProvider? GetNovaContainer(this IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return provider.GetService(typeof(IServiceScopeFactory)) as ServiceProvider;
    }
}
