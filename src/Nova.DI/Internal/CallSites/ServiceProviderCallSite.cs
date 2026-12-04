namespace Nova.DI.Internal;

internal sealed class ServiceProviderCallSite : ServiceCallSite
{
    public ServiceProviderCallSite(Type serviceType)
        : base(ResultCache.None(serviceType))
    {
        ServiceType = serviceType;
    }

    public override Type ServiceType { get; }

    public override Type? ImplementationType => null;

    public override CallSiteKind Kind => CallSiteKind.ServiceProvider;
}
