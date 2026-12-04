using System.Reflection;

namespace Nova.DI.Internal;

internal sealed class RuntimeResolver : CallSiteVisitor<ServiceScope, object?>
{
    private RuntimeResolver()
    {
    }

    public static RuntimeResolver Instance { get; } = new();

    public object? Resolve(ServiceCallSite callSite, ServiceScope scope) => VisitCallSite(callSite, scope);

    protected override object? VisitRootCache(ServiceCallSite callSite, ServiceScope scope)
    {
        if (callSite.HasValue)
        {
            return callSite.Value;
        }

        var root = scope.RootProvider.RootScope;
        var value = root.GetOrCreate(callSite.Cache.Key, callSite, static (site, rootScope) => Instance.VisitCallSiteMain(site, rootScope));
        callSite.Value = value;
        return value;
    }

    protected override object? VisitScopeCache(ServiceCallSite callSite, ServiceScope scope)
        => scope.GetOrCreate(callSite.Cache.Key, callSite, static (site, owner) => Instance.VisitCallSiteMain(site, owner));

    protected override object? VisitDisposeCache(ServiceCallSite callSite, ServiceScope scope)
        => scope.CaptureDisposableTransient(VisitCallSiteMain(callSite, scope));

    protected override object? VisitConstructor(ConstructorCallSite callSite, ServiceScope scope)
    {
        var parameters = callSite.ParameterCallSites;
        if (parameters.Length == 0)
        {
            return callSite.Constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, [], null);
        }

        var arguments = new object?[parameters.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = VisitCallSite(parameters[i], scope);
        }

        return callSite.Constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);
    }

    protected override object? VisitFactory(FactoryCallSite callSite, ServiceScope scope)
        => callSite.Factory is not null
            ? callSite.Factory(scope.Facade)
            : callSite.KeyedFactory!(scope.Facade, callSite.ServiceKey);

    protected override object? VisitConstant(ConstantCallSite callSite, ServiceScope scope) => callSite.Instance;

    protected override object? VisitEnumerable(EnumerableCallSite callSite, ServiceScope scope)
    {
        var items = callSite.Items;
        var array = Array.CreateInstance(callSite.ItemType, items.Length);
        for (var i = 0; i < items.Length; i++)
        {
            array.SetValue(VisitCallSite(items[i], scope), i);
        }

        return array;
    }

    protected override object? VisitServiceProvider(ServiceProviderCallSite callSite, ServiceScope scope) => scope.Facade;

    protected override object? VisitScopeFactory(ScopeFactoryCallSite callSite, ServiceScope scope) => scope.RootProvider;
}
