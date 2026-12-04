using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Interop;

internal sealed class MsServiceProvider : IKeyedServiceProvider, Ms.IKeyedServiceProvider, IDisposable, IAsyncDisposable
{
    private readonly IKeyedServiceProvider _inner;
    private readonly bool _preserveNovaExceptions;

    public MsServiceProvider(IKeyedServiceProvider inner, bool preserveNovaExceptions)
    {
        _inner = inner;
        _preserveNovaExceptions = preserveNovaExceptions;
    }

    public IKeyedServiceProvider Inner => _inner;

    public object? GetService(Type serviceType)
    {
        try
        {
            return _inner.GetService(serviceType);
        }
        catch (DependencyInjectionException exception) when (!_preserveNovaExceptions)
        {
            throw Translate(exception);
        }
    }

    public object? GetKeyedService(Type serviceType, object? serviceKey)
    {
        try
        {
            return _inner.GetKeyedService(serviceType, DescriptorConverter.ToNovaKey(serviceKey));
        }
        catch (DependencyInjectionException exception) when (!_preserveNovaExceptions)
        {
            throw Translate(exception);
        }
    }

    public object GetRequiredKeyedService(Type serviceType, object? serviceKey)
    {
        var service = GetKeyedService(serviceType, serviceKey);
        if (service is not null)
        {
            return service;
        }

        var exception = ResolutionException.NotRegistered(serviceType, serviceKey);
        throw _preserveNovaExceptions ? exception : Translate(exception);
    }

    public void Dispose() => (_inner as IDisposable)?.Dispose();

    public ValueTask DisposeAsync() => _inner is IAsyncDisposable disposable ? disposable.DisposeAsync() : default;

    private static InvalidOperationException Translate(DependencyInjectionException exception)
        => new(exception.Message, exception);
}

internal sealed class MsScopeFactory : Ms.IServiceScopeFactory
{
    private readonly IServiceScopeFactory _inner;

    public MsScopeFactory(IServiceScopeFactory inner)
    {
        _inner = inner;
    }

    public Ms.IServiceScope CreateScope() => new MsScope(_inner.CreateScope());
}

internal sealed class MsScope : Ms.IServiceScope, IAsyncDisposable
{
    private readonly IServiceScope _inner;

    public MsScope(IServiceScope inner)
    {
        _inner = inner;
    }

    public IServiceProvider ServiceProvider => _inner.ServiceProvider;

    public void Dispose() => _inner.Dispose();

    public ValueTask DisposeAsync() => _inner.DisposeAsync();
}

internal sealed class MsIsService : Ms.IServiceProviderIsKeyedService
{
    private readonly ServiceProvider _provider;

    public MsIsService(ServiceProvider provider)
    {
        _provider = provider;
    }

    public bool IsService(Type serviceType) => _provider.IsService(serviceType);

    public bool IsKeyedService(Type serviceType, object? serviceKey)
        => _provider.IsKeyedService(serviceType, DescriptorConverter.ToNovaKey(serviceKey));
}
