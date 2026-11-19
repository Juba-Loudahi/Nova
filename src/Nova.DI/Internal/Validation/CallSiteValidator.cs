using System.Collections.Concurrent;

namespace Nova.DI.Internal;

internal sealed class CallSiteValidator : CallSiteVisitor<CallSiteValidator.State, Type?>
{
    private readonly ConcurrentDictionary<ServiceCallSite, Type?> _scopedDependencies = new(ReferenceEqualityComparer.Instance);

    public Type? Validate(ServiceCallSite callSite)
    {
        if (_scopedDependencies.TryGetValue(callSite, out var known))
        {
            return known;
        }

        return _scopedDependencies.GetOrAdd(callSite, static (site, validator) => validator.VisitCallSite(site, default), this);
    }

    protected override Type? VisitRootCache(ServiceCallSite callSite, State state)
        => VisitCallSiteMain(callSite, new State(callSite));

    protected override Type? VisitScopeCache(ServiceCallSite callSite, State state)
    {
        if (callSite.Kind == CallSiteKind.Enumerable)
        {
            return VisitCallSiteMain(callSite, state);
        }

        if (state.Singleton is not null)
        {
            throw new CaptiveDependencyException(state.Singleton.ServiceType, callSite.ServiceType);
        }

        VisitCallSiteMain(callSite, state);
        return callSite.ServiceType;
    }

    protected override Type? VisitConstructor(ConstructorCallSite callSite, State state)
    {
        Type? firstScoped = null;
        foreach (var parameter in callSite.ParameterCallSites)
        {
            var scoped = VisitCallSite(parameter, state);
            firstScoped ??= scoped;
        }

        return firstScoped;
    }

    protected override Type? VisitEnumerable(EnumerableCallSite callSite, State state)
    {
        Type? firstScoped = null;
        foreach (var item in callSite.Items)
        {
            var scoped = VisitCallSite(item, state);
            firstScoped ??= scoped;
        }

        return firstScoped;
    }

    protected override Type? VisitFactory(FactoryCallSite callSite, State state) => null;

    protected override Type? VisitConstant(ConstantCallSite callSite, State state) => null;

    protected override Type? VisitServiceProvider(ServiceProviderCallSite callSite, State state) => null;

    protected override Type? VisitScopeFactory(ScopeFactoryCallSite callSite, State state) => null;

    internal readonly record struct State(ServiceCallSite? Singleton);
}
