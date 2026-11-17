using System.Diagnostics;

namespace Nova.DI.Internal;

internal sealed class CompiledEngine : ResolverEngine
{
    private readonly ExpressionResolverBuilder _builder;

    public CompiledEngine(ExpressionResolverBuilder builder)
    {
        _builder = builder;
    }

    public override ResolverMode Mode => ResolverMode.Compiled;

    public override ServiceAccessor CreateAccessor(ServiceCallSite callSite, Type? scopedDependency)
    {
        var started = Stopwatch.GetTimestamp();
        var accessor = new ServiceAccessor(callSite, scopedDependency, _builder.Build(callSite));
        accessor.MarkCompiled(accessor.Resolve);
        NovaEventSource.Log.ResolverCompiled(callSite.ServiceType, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return accessor;
    }
}
