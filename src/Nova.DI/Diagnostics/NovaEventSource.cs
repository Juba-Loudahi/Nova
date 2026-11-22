using System.Diagnostics.Tracing;

namespace Nova.DI.Internal;

[EventSource(Name = "Nova-DI")]
internal sealed class NovaEventSource : EventSource
{
    public static readonly NovaEventSource Log = new();

    private NovaEventSource()
    {
    }

    [NonEvent]
    public void ContainerBuilt(int registrations, double milliseconds)
    {
        if (IsEnabled())
        {
            ContainerBuiltEvent(registrations, milliseconds);
        }
    }

    [NonEvent]
    public void ResolverCompiled(Type serviceType, double milliseconds)
    {
        if (IsEnabled())
        {
            ResolverCompiled(serviceType.FullName ?? serviceType.Name, milliseconds);
        }
    }

    [NonEvent]
    public void CompilationFailed(Type serviceType, string reason)
    {
        if (IsEnabled())
        {
            CompilationFailed(serviceType.FullName ?? serviceType.Name, reason);
        }
    }

    [NonEvent]
    public void RootDisposableTransient(Type implementationType)
    {
        if (IsEnabled())
        {
            RootDisposableTransient(implementationType.FullName ?? implementationType.Name);
        }
    }

    [NonEvent]
    public void ScopeDisposed(bool isRoot, int disposedServices)
    {
        if (IsEnabled())
        {
            ScopeDisposed(isRoot ? 1 : 0, disposedServices);
        }
    }

    [Event(1, Level = EventLevel.Informational, Message = "Container built with {0} registrations in {1} ms")]
    private void ContainerBuiltEvent(int registrations, double milliseconds) => WriteEvent(1, registrations, milliseconds);

    [Event(2, Level = EventLevel.Verbose, Message = "Resolver for {0} compiled in {1} ms")]
    private void ResolverCompiled(string serviceType, double milliseconds) => WriteEvent(2, serviceType, milliseconds);

    [Event(3, Level = EventLevel.Warning, Message = "Compilation of the resolver for {0} failed: {1}")]
    private void CompilationFailed(string serviceType, string reason) => WriteEvent(3, serviceType, reason);

    [Event(4, Level = EventLevel.Warning, Message = "Disposable transient {0} captured by the root scope")]
    private void RootDisposableTransient(string implementationType) => WriteEvent(4, implementationType);

    [Event(5, Level = EventLevel.Verbose, Message = "Scope disposed (root: {0}) with {1} disposable services")]
    private void ScopeDisposed(int isRoot, int disposedServices) => WriteEvent(5, isRoot, disposedServices);
}
