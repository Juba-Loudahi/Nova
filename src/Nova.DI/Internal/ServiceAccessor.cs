namespace Nova.DI.Internal;

internal sealed class ServiceAccessor
{
    private Func<ServiceScope, object?> _resolve;
    private int _compiled;

    public ServiceAccessor(ServiceCallSite? callSite, Type? scopedDependency, Func<ServiceScope, object?> resolve)
    {
        CallSite = callSite;
        ScopedDependency = scopedDependency;
        _resolve = resolve;
    }

    public static ServiceAccessor NotFound { get; } = new(null, null, static _ => null);

    public ServiceCallSite? CallSite { get; }

    public Type? ScopedDependency { get; }

    public Func<ServiceScope, object?> Resolve
    {
        get => Volatile.Read(ref _resolve);
        set => Volatile.Write(ref _resolve, value);
    }

    public bool IsCompiled => Volatile.Read(ref _compiled) == 1;

    public void MarkCompiled(Func<ServiceScope, object?> compiled)
    {
        Resolve = compiled;
        Volatile.Write(ref _compiled, 1);
    }
}
