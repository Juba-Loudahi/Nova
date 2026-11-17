using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Nova.DI.Internal;

namespace Nova.DI;

public sealed class ServiceProvider : IKeyedServiceProvider, IServiceScopeFactory, IServiceProviderIsKeyedService, IDisposable, IAsyncDisposable
{
    private readonly ServiceProviderOptions _options;
    private readonly CallSiteFactory _callSiteFactory;
    private readonly CallSiteValidator? _validator;
    private readonly ResolverEngine _engine;
    private readonly ConcurrentDictionary<Type, ServiceAccessor> _accessors = new();
    private readonly ConcurrentDictionary<ServiceIdentifier, ServiceAccessor> _keyedAccessors = new();
    private readonly Func<Type, ServiceAccessor> _createAccessor;
    private readonly Func<ServiceIdentifier, ServiceAccessor> _createKeyedAccessor;
    private readonly ConcurrentDictionary<Type, byte> _rootDisposableTransients = new();
    private long _scopesCreated;
    private long _scopesDisposed;
    private long _rootDisposableTransientCount;

    internal ServiceProvider(ServiceDescriptor[] descriptors, ServiceProviderOptions options)
    {
        var started = Stopwatch.GetTimestamp();
        _options = options;
        RootScope = new ServiceScope(this, isRoot: true);
        _callSiteFactory = new CallSiteFactory(descriptors);
        _validator = options.ValidateScopes ? new CallSiteValidator() : null;
        _engine = ResolverEngine.Create(options, RootScope);
        _createAccessor = type => CreateAccessor(new ServiceIdentifier(type));
        _createKeyedAccessor = CreateAccessor;
        Diagnostics = new ContainerDiagnostics(this);
        if (options.ValidateOnBuild)
        {
            ValidateAll(descriptors.Length);
        }

        BuildDuration = Stopwatch.GetElapsedTime(started);
        NovaEventSource.Log.ContainerBuilt(descriptors.Length, BuildDuration.TotalMilliseconds);
    }

    public ServiceProviderOptions Options => _options;

    public ContainerDiagnostics Diagnostics { get; }

    public TimeSpan BuildDuration { get; }

    public IKeyedServiceProvider RootServiceProvider => RootScope.Facade;

    internal ServiceScope RootScope { get; }

    internal CallSiteFactory CallSiteFactory => _callSiteFactory;

    internal CallSiteValidator? Validator => _validator;

    internal ResolverEngine Engine => _engine;

    internal IEnumerable<ServiceAccessor> Accessors => _accessors.Values.Concat(_keyedAccessors.Values);

    internal long ScopesCreated => Interlocked.Read(ref _scopesCreated);

    internal long ScopesDisposed => Interlocked.Read(ref _scopesDisposed);

    internal long RootDisposableTransientCount => Interlocked.Read(ref _rootDisposableTransientCount);

    internal IEnumerable<Type> RootDisposableTransientTypes => _rootDisposableTransients.Keys;

    public object? GetService(Type serviceType) => GetService(serviceType, RootScope);

    public object? GetKeyedService(Type serviceType, object? serviceKey) => GetKeyedService(serviceType, serviceKey, RootScope);

    public object GetRequiredKeyedService(Type serviceType, object? serviceKey)
        => GetKeyedService(serviceType, serviceKey, RootScope) ?? throw ResolutionException.NotRegistered(serviceType, serviceKey);

    public IServiceScope CreateScope()
    {
        ObjectDisposedException.ThrowIf(RootScope.IsDisposed, this);
        Interlocked.Increment(ref _scopesCreated);
        return new ServiceScope(this, isRoot: false);
    }

    public bool IsService(Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        return _callSiteFactory.IsService(serviceType);
    }

    public bool IsKeyedService(Type serviceType, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        return _callSiteFactory.IsService(new ServiceIdentifier(serviceType, serviceKey));
    }

    public void Dispose() => RootScope.Dispose();

    public ValueTask DisposeAsync() => RootScope.DisposeAsync();

    internal object? GetService(Type serviceType, ServiceScope scope)
    {
        if (RootScope.IsDisposed)
        {
            ThrowDisposed();
        }

        var accessor = _accessors.GetOrAdd(serviceType, _createAccessor);
        if (accessor.ScopedDependency is not null && scope.IsRoot)
        {
            throw ScopeValidationException.ResolvedFromRoot(serviceType, accessor.ScopedDependency);
        }

        return accessor.Resolve(scope);
    }

    internal object? GetKeyedService(Type serviceType, object? serviceKey, ServiceScope scope)
    {
        if (serviceKey is null)
        {
            return GetService(serviceType, scope);
        }

        ArgumentNullException.ThrowIfNull(serviceType);
        if (RootScope.IsDisposed)
        {
            ThrowDisposed();
        }

        if (ReferenceEquals(serviceKey, KeyedService.AnyKey)
            && !(serviceType.IsConstructedGenericType && serviceType.GetGenericTypeDefinition() == typeof(IEnumerable<>)))
        {
            throw ResolutionException.AnyKeyResolution(serviceType);
        }

        var accessor = _keyedAccessors.GetOrAdd(new ServiceIdentifier(serviceType, serviceKey), _createKeyedAccessor);
        if (accessor.ScopedDependency is not null && scope.IsRoot)
        {
            throw ScopeValidationException.ResolvedFromRoot(serviceType, accessor.ScopedDependency);
        }

        return accessor.Resolve(scope);
    }

    internal IKeyedServiceProvider CreateFacade(ServiceScope scope)
    {
        if (_options.ProviderFacade is not null)
        {
            return _options.ProviderFacade(scope.IsRoot ? this : scope);
        }

        return scope.IsRoot ? this : scope;
    }

    internal void OnRootDisposableTransient(object service)
    {
        var type = service.GetType();
        if (_options.RootDisposableTransients == RootDisposableTransientPolicy.Throw)
        {
            (service as IDisposable)?.Dispose();
            throw ScopeValidationException.DisposableTransientFromRoot(type);
        }

        Interlocked.Increment(ref _rootDisposableTransientCount);
        if (_rootDisposableTransients.TryAdd(type, 0))
        {
            NovaEventSource.Log.RootDisposableTransient(type);
        }
    }

    internal void OnScopeDisposed(ServiceScope scope, int disposedServices)
    {
        if (!scope.IsRoot)
        {
            Interlocked.Increment(ref _scopesDisposed);
        }

        NovaEventSource.Log.ScopeDisposed(scope.IsRoot, disposedServices);
    }

    internal ServiceAccessor CreateAccessor(ServiceIdentifier id)
    {
        if (id.ServiceType.ContainsGenericParameters)
        {
            var type = id.ServiceType;
            return new ServiceAccessor(null, null, _ => throw new ArgumentException(ResolutionException.OpenGenericRequested(type).Message));
        }

        var callSite = _callSiteFactory.GetCallSite(id, new CallSiteChain());
        if (callSite is null)
        {
            return ServiceAccessor.NotFound;
        }

        var scopedDependency = _validator?.Validate(callSite);
        return _engine.CreateAccessor(callSite, scopedDependency);
    }

    private void ValidateAll(int descriptorCount)
    {
        List<Exception>? errors = null;
        List<string>? lines = null;
        for (var i = 0; i < descriptorCount; i++)
        {
            try
            {
                var callSite = _callSiteFactory.GetCallSite(i, new CallSiteChain());
                if (callSite is not null)
                {
                    _validator?.Validate(callSite);
                }
            }
            catch (DependencyInjectionException exception)
            {
                (errors ??= []).Add(exception);
                (lines ??= []).Add($"  - {_callSiteFactory.Descriptors[i]}: {exception.Message}");
            }
        }

        if (errors is not null)
        {
            throw new AggregateException(
                $"The container is misconfigured: {errors.Count} registration(s) can never be constructed.{Environment.NewLine}{string.Join(Environment.NewLine, lines!)}",
                errors);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ThrowDisposed() => throw new ObjectDisposedException(nameof(ServiceProvider), "The service provider has been disposed.");
}
