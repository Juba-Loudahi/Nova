namespace Nova.DI.Internal;

internal sealed class ScopeFactoryCallSite : ServiceCallSite
{
    public ScopeFactoryCallSite(Type serviceType)
        : base(ResultCache.None(serviceType))
    {
        ServiceType = serviceType;
    }

    public override Type ServiceType { get; }

    public override Type? ImplementationType => typeof(ServiceProvider);

    public override CallSiteKind Kind => CallSiteKind.ScopeFactory;
}
