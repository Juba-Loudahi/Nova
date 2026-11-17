namespace Nova.DI.Internal;

internal sealed class RuntimeEngine : ResolverEngine
{
    public override ResolverMode Mode => ResolverMode.Runtime;

    public override ServiceAccessor CreateAccessor(ServiceCallSite callSite, Type? scopedDependency)
        => new(callSite, scopedDependency, scope => RuntimeResolver.Instance.Resolve(callSite, scope));
}
