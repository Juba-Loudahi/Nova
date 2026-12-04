using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace Nova.DI.Internal;

internal sealed class ExpressionResolverBuilder : CallSiteVisitor<object?, Expression>
{
    private static readonly ParameterExpression Scope = Expression.Parameter(typeof(ServiceScope), "scope");

    private static readonly MethodInfo ResolveCachedMethod =
        typeof(ServiceScope).GetMethod(nameof(ServiceScope.ResolveCached), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly MethodInfo ResolveCachedGuardedMethod =
        typeof(ServiceScope).GetMethod(nameof(ServiceScope.ResolveCachedGuarded), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly MethodInfo EnsureStackMethod =
        typeof(System.Runtime.CompilerServices.RuntimeHelpers).GetMethod(nameof(System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack), BindingFlags.Static | BindingFlags.Public)!;

    private static readonly MethodInfo CaptureDisposableTransientMethod =
        typeof(ServiceScope).GetMethod(nameof(ServiceScope.CaptureDisposableTransient), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly PropertyInfo FacadeProperty =
        typeof(ServiceScope).GetProperty(nameof(ServiceScope.Facade), BindingFlags.Instance | BindingFlags.Public)!;

    private static readonly MethodInfo InvokeFactoryMethod =
        typeof(Func<IServiceProvider, object?>).GetMethod(nameof(Func<IServiceProvider, object?>.Invoke))!;

    private static readonly MethodInfo InvokeKeyedFactoryMethod =
        typeof(Func<IServiceProvider, object?, object?>).GetMethod(nameof(Func<IServiceProvider, object?, object?>.Invoke))!;

    private readonly ServiceScope _root;
    private readonly ConcurrentDictionary<ServiceCacheKey, Func<ServiceScope, object?>> _scopedFactories = new();
    private readonly ConcurrentDictionary<ServiceCallSite, bool> _opaque = new(ReferenceEqualityComparer.Instance);

    public ExpressionResolverBuilder(ServiceScope root)
    {
        _root = root;
    }

    public Func<ServiceScope, object?> Build(ServiceCallSite callSite)
    {
        if (callSite.Cache.Location == CacheLocation.Root)
        {
            var instance = RuntimeResolver.Instance.Resolve(callSite, _root);
            return _ => instance;
        }

        return Compile(VisitCallSite(callSite, null));
    }

    internal static Func<ServiceScope, object?> Compile(Expression body)
        => Expression.Lambda<Func<ServiceScope, object?>>(ToObject(body), Scope).Compile();

    protected override Expression VisitRootCache(ServiceCallSite callSite, object? argument)
    {
        var instance = RuntimeResolver.Instance.Resolve(callSite, _root);
        var type = instance is not null && callSite.ServiceType.IsInstanceOfType(instance) ? callSite.ServiceType : typeof(object);
        return Expression.Constant(instance, type);
    }

    protected override Expression VisitScopeCache(ServiceCallSite callSite, object? argument)
    {
        var create = _scopedFactories.GetOrAdd(
            callSite.Cache.Key,
            static (_, state) => Compile(state.Builder.VisitCallSiteMain(state.Site, null)),
            (Builder: this, Site: callSite));
        var call = Expression.Call(
            Scope,
            IsOpaque(callSite) ? ResolveCachedGuardedMethod : ResolveCachedMethod,
            Expression.Constant(callSite.Cache.Key, typeof(ServiceCacheKey)),
            Expression.Constant(create, typeof(Func<ServiceScope, object?>)));
        return ConvertTo(call, callSite.ServiceType);
    }

    protected override Expression VisitDisposeCache(ServiceCallSite callSite, object? argument)
    {
        var call = Expression.Call(Scope, CaptureDisposableTransientMethod, ToObject(VisitCallSiteMain(callSite, argument)));
        return ConvertTo(call, callSite.ServiceType);
    }

    protected override Expression VisitConstructor(ConstructorCallSite callSite, object? argument)
    {
        var parameters = callSite.Constructor.GetParameters();
        if (parameters.Length == 0)
        {
            return Expression.New(callSite.Constructor);
        }

        var arguments = new Expression[parameters.Length];
        var exposesProvider = false;
        for (var i = 0; i < arguments.Length; i++)
        {
            var parameter = callSite.ParameterCallSites[i];
            exposesProvider |= parameter.Kind is CallSiteKind.ServiceProvider or CallSiteKind.ScopeFactory;
            arguments[i] = ConvertTo(VisitCallSite(parameter, argument), parameters[i].ParameterType);
        }

        var creation = Expression.New(callSite.Constructor, arguments);
        return exposesProvider ? Guarded(creation) : creation;
    }

    protected override Expression VisitFactory(FactoryCallSite callSite, object? argument)
    {
        var facade = Expression.Property(Scope, FacadeProperty);
        if (callSite.Factory is not null)
        {
            return Guarded(Expression.Call(
                Expression.Constant(callSite.Factory, typeof(Func<IServiceProvider, object?>)),
                InvokeFactoryMethod,
                facade));
        }

        return Guarded(Expression.Call(
            Expression.Constant(callSite.KeyedFactory, typeof(Func<IServiceProvider, object?, object?>)),
            InvokeKeyedFactoryMethod,
            facade,
            Expression.Constant(callSite.ServiceKey, typeof(object))));
    }

    internal bool IsOpaque(ServiceCallSite callSite)
    {
        if (_opaque.TryGetValue(callSite, out var known))
        {
            return known;
        }

        var opaque = callSite.Kind switch
        {
            CallSiteKind.Factory or CallSiteKind.ServiceProvider or CallSiteKind.ScopeFactory => true,
            CallSiteKind.Constructor => ((ConstructorCallSite)callSite).ParameterCallSites.Any(p => p.Cache.Location != CacheLocation.Root && IsOpaque(p)),
            CallSiteKind.Enumerable => ((EnumerableCallSite)callSite).Items.Any(i => i.Cache.Location != CacheLocation.Root && IsOpaque(i)),
            _ => false,
        };
        _opaque[callSite] = opaque;
        return opaque;
    }

    private static BlockExpression Guarded(Expression expression)
        => Expression.Block(expression.Type, Expression.Call(EnsureStackMethod), expression);

    protected override Expression VisitConstant(ConstantCallSite callSite, object? argument)
    {
        var instance = callSite.Instance;
        if (instance is null)
        {
            return callSite.ServiceType.IsValueType && Nullable.GetUnderlyingType(callSite.ServiceType) is null
                ? Expression.Default(callSite.ServiceType)
                : Expression.Constant(null, callSite.ServiceType);
        }

        var type = callSite.ServiceType.IsInstanceOfType(instance) ? callSite.ServiceType : typeof(object);
        return Expression.Constant(instance, type);
    }

    protected override Expression VisitEnumerable(EnumerableCallSite callSite, object? argument)
    {
        var items = new Expression[callSite.Items.Length];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = ConvertTo(VisitCallSite(callSite.Items[i], argument), callSite.ItemType);
        }

        return Expression.NewArrayInit(callSite.ItemType, items);
    }

    protected override Expression VisitServiceProvider(ServiceProviderCallSite callSite, object? argument)
        => ConvertTo(Expression.Property(Scope, FacadeProperty), callSite.ServiceType);

    protected override Expression VisitScopeFactory(ScopeFactoryCallSite callSite, object? argument)
        => Expression.Constant(_root.RootProvider, callSite.ServiceType);

    private static Expression ToObject(Expression expression) => ConvertTo(expression, typeof(object));

    private static Expression ConvertTo(Expression expression, Type type)
    {
        if (expression.Type == type)
        {
            return expression;
        }

        if (!expression.Type.IsValueType && type.IsAssignableFrom(expression.Type))
        {
            return expression;
        }

        return Expression.Convert(expression, type);
    }
}
