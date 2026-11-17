using System.Runtime.ExceptionServices;

namespace Nova.DI.Internal;

internal sealed class ServiceScope : IServiceScope, IKeyedServiceProvider
{
    private static readonly List<object> NoDisposables = [];

    private readonly Dictionary<ServiceCacheKey, object?> _resolved = [];
    private readonly IKeyedServiceProvider _facade;
    private List<object>? _disposables;
    private bool _disposed;

    public ServiceScope(ServiceProvider rootProvider, bool isRoot)
    {
        RootProvider = rootProvider;
        IsRoot = isRoot;
        _facade = rootProvider.CreateFacade(this);
    }

    public ServiceProvider RootProvider { get; }

    public bool IsRoot { get; }

    public bool IsDisposed => Volatile.Read(ref _disposed);

    public IServiceProvider ServiceProvider => _facade;

    public IKeyedServiceProvider Facade => _facade;

    internal int TrackedDisposableCount
    {
        get
        {
            lock (_resolved)
            {
                return _disposables?.Count ?? 0;
            }
        }
    }

    internal int CachedInstanceCount
    {
        get
        {
            lock (_resolved)
            {
                return _resolved.Count;
            }
        }
    }

    public object? GetService(Type serviceType)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        return RootProvider.GetService(serviceType, this);
    }

    public object? GetKeyedService(Type serviceType, object? serviceKey)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        return RootProvider.GetKeyedService(serviceType, serviceKey, this);
    }

    public object GetRequiredKeyedService(Type serviceType, object? serviceKey)
        => GetKeyedService(serviceType, serviceKey) ?? throw ResolutionException.NotRegistered(serviceType, serviceKey);

    internal object? GetOrCreate<TState>(ServiceCacheKey key, TState state, Func<TState, ServiceScope, object?> create)
    {
        lock (_resolved)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_resolved.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var stack = ResolutionStack.Current;
            if (stack.Contains(this, key))
            {
                throw new CircularDependencyException(stack.Cycle(this, key));
            }

            stack.Push(this, key);
            object? result;
            try
            {
                result = create(state, this);
            }
            finally
            {
                stack.Pop();
            }

            _resolved[key] = result;
            if (result is IDisposable or IAsyncDisposable && !IsSelf(result))
            {
                (_disposables ??= []).Add(result);
            }

            return result;
        }
    }

    internal object? ResolveCached(ServiceCacheKey key, Func<ServiceScope, object?> create)
    {
        lock (_resolved)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_resolved.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var result = create(this);
            _resolved[key] = result;
            if (result is IDisposable or IAsyncDisposable && !IsSelf(result))
            {
                (_disposables ??= []).Add(result);
            }

            return result;
        }
    }

    internal object? ResolveCachedGuarded(ServiceCacheKey key, Func<ServiceScope, object?> create)
    {
        lock (_resolved)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_resolved.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var stack = ResolutionStack.Current;
            if (stack.Contains(this, key))
            {
                throw new CircularDependencyException(stack.Cycle(this, key));
            }

            stack.Push(this, key);
            object? result;
            try
            {
                result = create(this);
            }
            finally
            {
                stack.Pop();
            }

            _resolved[key] = result;
            if (result is IDisposable or IAsyncDisposable && !IsSelf(result))
            {
                (_disposables ??= []).Add(result);
            }

            return result;
        }
    }

    internal object? CaptureDisposableTransient(object? service)
    {
        if (service is not (IDisposable or IAsyncDisposable) || IsSelf(service))
        {
            return service;
        }

        if (IsRoot)
        {
            RootProvider.OnRootDisposableTransient(service);
        }

        return Track(service);
    }

    internal object? CaptureDisposable(object? service)
    {
        if (service is not (IDisposable or IAsyncDisposable) || IsSelf(service))
        {
            return service;
        }

        return Track(service);
    }

    private object Track(object service)
    {
        bool disposed;
        lock (_resolved)
        {
            disposed = _disposed;
            if (!disposed)
            {
                (_disposables ??= []).Add(service);
            }
        }

        if (disposed)
        {
            DisposeOrphan(service);
            ObjectDisposedException.ThrowIf(true, this);
        }

        return service;
    }

    public void Dispose()
    {
        var disposables = BeginDispose();
        if (disposables is null)
        {
            return;
        }

        List<Exception>? errors = null;
        for (var i = disposables.Count - 1; i >= 0; i--)
        {
            var service = disposables[i];
            try
            {
                if (service is IDisposable disposable)
                {
                    disposable.Dispose();
                }
                else
                {
                    throw new InvalidOperationException(
                        $"'{TypeNames.Of(service.GetType())}' only implements IAsyncDisposable. Dispose the scope or the provider with DisposeAsync() (for example with 'await using').");
                }
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
        }

        RootProvider.OnScopeDisposed(this, disposables.Count);
        ThrowIfAny(errors);
    }

    public async ValueTask DisposeAsync()
    {
        var disposables = BeginDispose();
        if (disposables is null)
        {
            return;
        }

        List<Exception>? errors = null;
        for (var i = disposables.Count - 1; i >= 0; i--)
        {
            var service = disposables[i];
            try
            {
                if (service is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    ((IDisposable)service).Dispose();
                }
            }
            catch (Exception exception)
            {
                (errors ??= []).Add(exception);
            }
        }

        RootProvider.OnScopeDisposed(this, disposables.Count);
        ThrowIfAny(errors);
    }

    private bool IsSelf(object service)
        => ReferenceEquals(service, this) || ReferenceEquals(service, _facade) || (IsRoot && ReferenceEquals(service, RootProvider));

    private List<object>? BeginDispose()
    {
        lock (_resolved)
        {
            if (_disposed)
            {
                return null;
            }

            Volatile.Write(ref _disposed, true);
            if (_resolved.Count > 0)
            {
                _resolved.Clear();
            }

            var disposables = _disposables ?? NoDisposables;
            _disposables = null;
            return disposables;
        }
    }

    private static void ThrowIfAny(List<Exception>? errors)
    {
        if (errors is null)
        {
            return;
        }

        if (errors.Count == 1)
        {
            ExceptionDispatchInfo.Throw(errors[0]);
        }

        throw new AggregateException("Several services failed while being disposed.", errors);
    }

    private static void DisposeOrphan(object service)
    {
        if (service is IDisposable disposable)
        {
            disposable.Dispose();
            return;
        }

        if (service is IAsyncDisposable asyncDisposable)
        {
            Task.Run(async () => await asyncDisposable.DisposeAsync().ConfigureAwait(false)).GetAwaiter().GetResult();
        }
    }
}
