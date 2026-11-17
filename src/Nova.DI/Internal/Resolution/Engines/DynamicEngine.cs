using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Nova.DI.Internal;

internal sealed class DynamicEngine : ResolverEngine
{
    private readonly ExpressionResolverBuilder _builder;
    private readonly int _threshold;

    public DynamicEngine(ExpressionResolverBuilder builder, int threshold)
    {
        _builder = builder;
        _threshold = Math.Max(threshold, 1);
    }

    public override ResolverMode Mode => ResolverMode.Dynamic;

    public override ServiceAccessor CreateAccessor(ServiceCallSite callSite, Type? scopedDependency)
    {
        var accessor = new ServiceAccessor(callSite, scopedDependency, static _ => null);
        var counter = new StrongBox<int>();
        var threshold = _threshold;
        accessor.Resolve = scope =>
        {
            if (Interlocked.Increment(ref counter.Value) == threshold)
            {
                ThreadPool.UnsafeQueueUserWorkItem(static state => state.Engine.CompileInBackground(state.Accessor), (Engine: this, Accessor: accessor), preferLocal: false);
            }

            return RuntimeResolver.Instance.Resolve(callSite, scope);
        };
        return accessor;
    }

    private void CompileInBackground(ServiceAccessor accessor)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            accessor.MarkCompiled(_builder.Build(accessor.CallSite!));
            NovaEventSource.Log.ResolverCompiled(accessor.CallSite!.ServiceType, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (Exception exception)
        {
            NovaEventSource.Log.CompilationFailed(accessor.CallSite!.ServiceType, exception.Message);
        }
    }
}
