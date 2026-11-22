namespace Nova.DI.Internal;

internal sealed class DependencyTreeBuilder : CallSiteVisitor<int, DependencyNode>
{
    private const int MaxDepth = 64;

    private DependencyTreeBuilder()
    {
    }

    public static DependencyTreeBuilder Instance { get; } = new();

    public DependencyNode Build(ServiceCallSite callSite) => VisitCallSite(callSite, 0);

    internal static string LifetimeOf(ServiceCallSite callSite) => callSite.Kind switch
    {
        CallSiteKind.Constant => "Instance",
        CallSiteKind.Enumerable => "Collection",
        CallSiteKind.ServiceProvider or CallSiteKind.ScopeFactory => "Built-in",
        _ => callSite.Cache.Location switch
        {
            CacheLocation.Root => nameof(ServiceLifetime.Singleton),
            CacheLocation.Scope => nameof(ServiceLifetime.Scoped),
            _ => nameof(ServiceLifetime.Transient),
        },
    };

    internal static string? KeyOf(ServiceCallSite callSite)
        => callSite.Cache.Key.Identifier.ServiceKey?.ToString();

    protected override DependencyNode VisitConstructor(ConstructorCallSite callSite, int depth)
    {
        var children = depth >= MaxDepth
            ? []
            : callSite.ParameterCallSites.Select(p => VisitCallSite(p, depth + 1)).ToArray();
        return Node(callSite, children);
    }

    protected override DependencyNode VisitEnumerable(EnumerableCallSite callSite, int depth)
    {
        var children = depth >= MaxDepth
            ? []
            : callSite.Items.Select(i => VisitCallSite(i, depth + 1)).ToArray();
        return Node(callSite, children);
    }

    protected override DependencyNode VisitFactory(FactoryCallSite callSite, int depth) => Node(callSite, []);

    protected override DependencyNode VisitConstant(ConstantCallSite callSite, int depth) => Node(callSite, []);

    protected override DependencyNode VisitServiceProvider(ServiceProviderCallSite callSite, int depth) => Node(callSite, []);

    protected override DependencyNode VisitScopeFactory(ScopeFactoryCallSite callSite, int depth) => Node(callSite, []);

    private static DependencyNode Node(ServiceCallSite callSite, DependencyNode[] children)
        => new(
            TypeNames.Of(callSite.ServiceType),
            callSite.ImplementationType is null ? null : TypeNames.Of(callSite.ImplementationType),
            LifetimeOf(callSite),
            callSite.Kind.ToString(),
            KeyOf(callSite),
            children);
}
