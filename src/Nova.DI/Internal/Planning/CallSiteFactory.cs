using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;

namespace Nova.DI.Internal;

internal sealed class CallSiteFactory
{
    private static readonly int[] NoIndices = [];

    private readonly ServiceDescriptor[] _descriptors;
    private readonly FrozenDictionary<ServiceIdentifier, int[]> _indices;
    private readonly FrozenDictionary<ServiceIdentifier, int[]> _decorators;
    private readonly FrozenDictionary<Type, ServiceCallSite> _builtIns;
    private readonly ConcurrentDictionary<ServiceCacheKey, ServiceCallSite> _cache = new();
    private readonly ConstructorSelector _constructorSelector;

    public CallSiteFactory(ServiceDescriptor[] descriptors)
    {
        _descriptors = descriptors;
        var indices = new Dictionary<ServiceIdentifier, List<int>>();
        var decorators = new Dictionary<ServiceIdentifier, List<int>>();
        for (var i = 0; i < descriptors.Length; i++)
        {
            var descriptor = descriptors[i];
            var target = descriptor.IsDecorator ? decorators : indices;
            var id = new ServiceIdentifier(descriptor.ServiceType, descriptor.ServiceKey);
            if (!target.TryGetValue(id, out var list))
            {
                list = [];
                target[id] = list;
            }

            list.Add(i);
        }

        _indices = indices.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        _decorators = decorators.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        _builtIns = new Dictionary<Type, ServiceCallSite>
        {
            [typeof(IServiceProvider)] = new ServiceProviderCallSite(typeof(IServiceProvider)),
            [typeof(IKeyedServiceProvider)] = new ServiceProviderCallSite(typeof(IKeyedServiceProvider)),
            [typeof(IServiceScopeFactory)] = new ScopeFactoryCallSite(typeof(IServiceScopeFactory)),
            [typeof(IServiceProviderIsService)] = new ScopeFactoryCallSite(typeof(IServiceProviderIsService)),
            [typeof(IServiceProviderIsKeyedService)] = new ScopeFactoryCallSite(typeof(IServiceProviderIsKeyedService)),
        }.ToFrozenDictionary();
        _constructorSelector = new ConstructorSelector(CanResolve);
    }

    public IReadOnlyList<ServiceDescriptor> Descriptors => _descriptors;

    public int CachedCallSiteCount => _cache.Count;

    public bool IsService(Type type) => IsService(new ServiceIdentifier(type));

    public bool IsService(ServiceIdentifier id)
    {
        var type = id.ServiceType;
        if (type.ContainsGenericParameters)
        {
            return false;
        }

        if (id.ServiceKey is null && _builtIns.ContainsKey(type))
        {
            return true;
        }

        if (TryGetIndices(id, out _))
        {
            return true;
        }

        if (type.IsConstructedGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IEnumerable<>))
            {
                return !type.GenericTypeArguments[0].ContainsGenericParameters;
            }

            return TryGetIndices(id.WithType(definition), out _);
        }

        return false;
    }

    public ServiceCallSite? GetCallSite(ServiceIdentifier id, CallSiteChain chain)
    {
        var type = id.ServiceType;
        if (id.ServiceKey is null && _builtIns.TryGetValue(type, out var builtIn))
        {
            return builtIn;
        }

        if (TryGetIndices(id, out var exact))
        {
            return CreateForDescriptor(exact[^1], id, chain, throwOnConstraintViolation: true);
        }

        if (type.IsConstructedGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(IEnumerable<>))
            {
                return CreateEnumerable(id, chain);
            }

            if (TryGetIndices(id.WithType(definition), out var open))
            {
                return CreateForDescriptor(open[^1], id, chain, throwOnConstraintViolation: true);
            }
        }

        return null;
    }

    public ServiceCallSite? GetCallSite(int descriptorIndex, CallSiteChain chain)
    {
        var descriptor = _descriptors[descriptorIndex];
        if (descriptor.IsDecorator
            || descriptor.ServiceType.ContainsGenericParameters
            || ReferenceEquals(descriptor.ServiceKey, KeyedService.AnyKey))
        {
            return null;
        }

        return CreateForDescriptor(descriptorIndex, new ServiceIdentifier(descriptor.ServiceType, descriptor.ServiceKey), chain, throwOnConstraintViolation: true);
    }

    private bool TryGetIndices(ServiceIdentifier id, out int[] indices)
    {
        if (_indices.TryGetValue(id, out indices!))
        {
            return true;
        }

        if (id.ServiceKey is not null && !ReferenceEquals(id.ServiceKey, KeyedService.AnyKey)
            && _indices.TryGetValue(new ServiceIdentifier(id.ServiceType, KeyedService.AnyKey), out indices!))
        {
            return true;
        }

        indices = NoIndices;
        return false;
    }

    private bool CanResolve(ParameterInfo parameter, object? requestedKey)
    {
        var binding = ParameterBinding.Of(parameter, requestedKey);
        return binding.Kind == ParameterBindingKind.ServiceKey || IsService(binding.Identifier);
    }

    private ServiceCallSite? CreateForDescriptor(int index, ServiceIdentifier id, CallSiteChain chain, bool throwOnConstraintViolation)
    {
        var decorators = DecoratorsFor(id);
        return CreateLayer(index, id, decorators, decorators.Length, chain, throwOnConstraintViolation);
    }

    private int[] DecoratorsFor(ServiceIdentifier id)
    {
        if (_decorators.Count == 0)
        {
            return NoIndices;
        }

        _decorators.TryGetValue(id, out var exact);
        int[]? open = null;
        if (id.ServiceType.IsConstructedGenericType)
        {
            _decorators.TryGetValue(id.WithType(id.ServiceType.GetGenericTypeDefinition()), out open);
        }

        if (exact is null)
        {
            return open ?? NoIndices;
        }

        if (open is null)
        {
            return exact;
        }

        var merged = new int[exact.Length + open.Length];
        exact.CopyTo(merged, 0);
        open.CopyTo(merged, exact.Length);
        Array.Sort(merged);
        return merged;
    }

    private ServiceCallSite? CreateLayer(int index, ServiceIdentifier id, int[] decorators, int layer, CallSiteChain chain, bool throwOnConstraintViolation)
    {
        var key = new ServiceCacheKey(id, index, layer);
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var inner = layer == 0
            ? CreateUndecorated(index, id, key, chain, throwOnConstraintViolation)
            : CreateLayer(index, id, decorators, layer - 1, chain, throwOnConstraintViolation);
        if (inner is null || layer == 0)
        {
            return inner is null ? null : _cache.GetOrAdd(key, inner);
        }

        var decoratorType = _descriptors[decorators[layer - 1]].ImplementationType!;
        if (decoratorType.IsGenericTypeDefinition)
        {
            decoratorType = CloseGeneric(decoratorType, id.ServiceType, throwOnConstraintViolation: false);
            if (decoratorType is null)
            {
                return _cache.GetOrAdd(key, inner);
            }
        }

        var lifetime = _descriptors[index].Lifetime;
        var cache = ResultCache.For(lifetime, key, decoratorType);
        var site = CreateConstructorCallSite(cache, key, id, decoratorType, chain, id.ServiceType, inner);
        return _cache.GetOrAdd(key, site);
    }

    private ServiceCallSite? CreateUndecorated(int index, ServiceIdentifier id, ServiceCacheKey key, CallSiteChain chain, bool throwOnConstraintViolation)
    {
        var descriptor = _descriptors[index];
        if (descriptor.ImplementationInstance is not null)
        {
            return new ConstantCallSite(id.ServiceType, descriptor.ImplementationInstance);
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return new FactoryCallSite(ResultCache.For(descriptor.Lifetime, key, null), id.ServiceType, descriptor.ImplementationFactory);
        }

        if (descriptor.KeyedImplementationFactory is not null)
        {
            return new FactoryCallSite(ResultCache.For(descriptor.Lifetime, key, null), id.ServiceType, descriptor.KeyedImplementationFactory, id.ServiceKey);
        }

        var implementation = descriptor.ImplementationType!;
        if (implementation.IsGenericTypeDefinition)
        {
            implementation = CloseGeneric(implementation, id.ServiceType, throwOnConstraintViolation);
            if (implementation is null)
            {
                return null;
            }
        }

        return CreateConstructorCallSite(ResultCache.For(descriptor.Lifetime, key, implementation), key, id, implementation, chain, null, null);
    }

    private ConstructorCallSite CreateConstructorCallSite(
        ResultCache cache,
        ServiceCacheKey key,
        ServiceIdentifier id,
        Type implementation,
        CallSiteChain chain,
        Type? decoratedType,
        ServiceCallSite? inner)
    {
        chain.Enter(key, implementation);
        try
        {
            var constructor = _constructorSelector.Select(implementation, id.ServiceKey, decoratedType);
            var parameters = constructor.GetParameters();
            var sites = parameters.Length == 0 ? [] : new ServiceCallSite[parameters.Length];
            var innerBound = inner is null;
            for (var i = 0; i < parameters.Length; i++)
            {
                var parameter = parameters[i];
                var binding = ParameterBinding.Of(parameter, id.ServiceKey);
                if (!innerBound && parameter.ParameterType == decoratedType && !binding.HasKeyAttribute)
                {
                    sites[i] = inner!;
                    innerBound = true;
                    continue;
                }

                sites[i] = CreateArgument(parameter, binding, id, implementation, chain);
            }

            return new ConstructorCallSite(cache, id.ServiceType, constructor, sites);
        }
        finally
        {
            chain.Exit(key);
        }
    }

    private ServiceCallSite CreateArgument(ParameterInfo parameter, ParameterBinding binding, ServiceIdentifier owner, Type implementation, CallSiteChain chain)
    {
        if (binding.Kind == ParameterBindingKind.ServiceKey)
        {
            var serviceKey = owner.ServiceKey;
            var parameterType = parameter.ParameterType;
            var acceptsNull = !parameterType.IsValueType || Nullable.GetUnderlyingType(parameterType) is not null;
            if ((serviceKey is null && !acceptsNull) || (serviceKey is not null && !parameterType.IsInstanceOfType(serviceKey)))
            {
                throw ResolutionException.InvalidServiceKeyType(parameterType, implementation, serviceKey);
            }

            return new ConstantCallSite(parameterType, serviceKey);
        }

        var site = GetCallSite(binding.Identifier, chain);
        if (site is not null)
        {
            return site;
        }

        if (ParameterDefaultValue.TryGet(parameter, out var value))
        {
            return new ConstantCallSite(parameter.ParameterType, value);
        }

        throw binding.Identifier.ServiceKey is null
            ? ResolutionException.MissingDependency(parameter.ParameterType, implementation, chain.DescribePath())
            : ResolutionException.MissingKeyedDependency(parameter.ParameterType, binding.Identifier.ServiceKey, implementation, chain.DescribePath());
    }

    private EnumerableCallSite CreateEnumerable(ServiceIdentifier id, CallSiteChain chain)
    {
        var key = new ServiceCacheKey(id, ServiceCacheKey.NoDescriptor);
        if (_cache.TryGetValue(key, out var cached))
        {
            return (EnumerableCallSite)cached;
        }

        var itemType = id.ServiceType.GenericTypeArguments[0];
        var items = new List<ServiceCallSite>();
        var location = CacheLocation.Root;
        chain.Enter(key, null);
        try
        {
            foreach (var index in MatchingDescriptors(itemType, id.ServiceKey))
            {
                var descriptorKey = _descriptors[index].ServiceKey;
                var itemKey = ReferenceEquals(id.ServiceKey, KeyedService.AnyKey) ? descriptorKey : id.ServiceKey;
                var item = CreateForDescriptor(index, new ServiceIdentifier(itemType, itemKey), chain, throwOnConstraintViolation: false);
                if (item is not null)
                {
                    items.Add(item);
                    location = CommonLocation(location, item);
                }
            }
        }
        finally
        {
            chain.Exit(key);
        }

        var cache = location is CacheLocation.Root or CacheLocation.Scope
            ? new ResultCache(location, key)
            : new ResultCache(CacheLocation.None, key);
        return (EnumerableCallSite)_cache.GetOrAdd(key, new EnumerableCallSite(cache, itemType, [.. items]));
    }

    private static CacheLocation CommonLocation(CacheLocation current, ServiceCallSite item)
        => (CacheLocation)Math.Max((int)current, (int)item.Cache.Location);

    private List<int> MatchingDescriptors(Type itemType, object? serviceKey)
    {
        var definition = itemType.IsConstructedGenericType ? itemType.GetGenericTypeDefinition() : null;
        var result = new List<int>();
        for (var i = 0; i < _descriptors.Length; i++)
        {
            var descriptor = _descriptors[i];
            if (descriptor.IsDecorator)
            {
                continue;
            }

            if (descriptor.ServiceType != itemType && descriptor.ServiceType != definition)
            {
                continue;
            }

            if (KeysMatch(serviceKey, descriptor.ServiceKey))
            {
                result.Add(i);
            }
        }

        return result;
    }

    private static bool KeysMatch(object? lookupKey, object? descriptorKey)
    {
        if (lookupKey is null || descriptorKey is null)
        {
            return lookupKey is null && descriptorKey is null;
        }

        if (ReferenceEquals(descriptorKey, KeyedService.AnyKey))
        {
            return false;
        }

        return ReferenceEquals(lookupKey, KeyedService.AnyKey) || lookupKey.Equals(descriptorKey);
    }

    private static Type? CloseGeneric(Type openImplementation, Type closedService, bool throwOnConstraintViolation)
    {
        try
        {
            return openImplementation.MakeGenericType(closedService.GenericTypeArguments);
        }
        catch (ArgumentException) when (!throwOnConstraintViolation)
        {
            return null;
        }
        catch (ArgumentException exception)
        {
            throw ResolutionException.GenericConstraintViolation(openImplementation, closedService, exception);
        }
    }
}
