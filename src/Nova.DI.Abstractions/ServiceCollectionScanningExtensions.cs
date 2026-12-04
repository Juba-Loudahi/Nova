using System.Reflection;
using Nova.DI.Internal;

namespace Nova.DI;

public static class ServiceCollectionScanningExtensions
{
    public static IServiceCollection AddAttributedServices(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assemblies);
        var decorators = new List<(int Order, Type Service, Type Decorator)>();
        foreach (var type in ConcreteTypes(assemblies))
        {
            foreach (var attribute in type.GetCustomAttributes<ServiceAttribute>(false))
            {
                foreach (var serviceType in ServiceTypesOf(type, attribute.ServiceType))
                {
                    var descriptor = ServiceDescriptor.DescribeKeyed(serviceType, attribute.Key, type, attribute.Lifetime);
                    if (attribute.TryAdd)
                    {
                        services.TryAdd(descriptor);
                    }
                    else
                    {
                        services.Add(descriptor);
                    }
                }
            }

            foreach (var attribute in type.GetCustomAttributes<DecoratorAttribute>(false))
            {
                decorators.Add((attribute.Order, attribute.ServiceType, type));
            }
        }

        foreach (var (_, service, decorator) in decorators.OrderBy(d => d.Order).ThenBy(d => d.Decorator.FullName, StringComparer.Ordinal))
        {
            services.Decorate(service, decorator);
        }

        return services;
    }

    public static IServiceCollection AddByConvention(
        this IServiceCollection services,
        Assembly assembly,
        ServiceLifetime lifetime = ServiceLifetime.Transient,
        Func<Type, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (var type in ConcreteTypes([assembly]))
        {
            if (filter is not null && !filter(type))
            {
                continue;
            }

            var conventionName = "I" + StripArity(type.Name);
            foreach (var candidate in type.GetInterfaces())
            {
                var service = candidate.IsGenericType && type.IsGenericTypeDefinition ? candidate.GetGenericTypeDefinition() : candidate;
                if (!string.Equals(StripArity(service.Name), conventionName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (type.IsGenericTypeDefinition && !service.IsGenericTypeDefinition)
                {
                    continue;
                }

                services.TryAdd(ServiceDescriptor.Describe(service, type, lifetime));
            }
        }

        return services;
    }

    public static IServiceCollection AddImplementationsOf<TService>(
        this IServiceCollection services,
        Assembly assembly,
        ServiceLifetime lifetime = ServiceLifetime.Transient)
        where TService : class
        => services.AddImplementationsOf(typeof(TService), assembly, lifetime);

    public static IServiceCollection AddImplementationsOf(
        this IServiceCollection services,
        Type serviceType,
        Assembly assembly,
        ServiceLifetime lifetime = ServiceLifetime.Transient)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (var type in ConcreteTypes([assembly]))
        {
            if (serviceType.IsGenericTypeDefinition)
            {
                if (type.IsGenericTypeDefinition && TypeGuard.ImplementsOpenGeneric(type, serviceType))
                {
                    services.TryAddEnumerable(ServiceDescriptor.Describe(serviceType, type, lifetime));
                }
                else if (!type.IsGenericTypeDefinition)
                {
                    foreach (var closed in ClosedVersionsOf(type, serviceType))
                    {
                        services.TryAddEnumerable(ServiceDescriptor.Describe(closed, type, lifetime));
                    }
                }
            }
            else if (!type.ContainsGenericParameters && serviceType.IsAssignableFrom(type))
            {
                services.TryAddEnumerable(ServiceDescriptor.Describe(serviceType, type, lifetime));
            }
        }

        return services;
    }

    private static IEnumerable<Type> ClosedVersionsOf(Type type, Type openService)
    {
        if (openService.IsInterface)
        {
            return type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == openService);
        }

        var result = new List<Type>();
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == openService)
            {
                result.Add(current);
            }
        }

        return result;
    }

    private static Type[] ServiceTypesOf(Type type, Type? declared)
    {
        if (declared is not null)
        {
            return [declared];
        }

        var interfaces = type.GetInterfaces()
            .Where(i => i.Namespace is null || !i.Namespace.StartsWith("System", StringComparison.Ordinal))
            .Select(i => type.IsGenericTypeDefinition && i.IsGenericType ? i.GetGenericTypeDefinition() : i)
            .Where(i => !type.IsGenericTypeDefinition || i.IsGenericTypeDefinition)
            .Distinct()
            .ToArray();
        return interfaces.Length == 0 ? [type] : interfaces;
    }

    private static IEnumerable<Type> ConcreteTypes(IEnumerable<Assembly> assemblies)
    {
        foreach (var assembly in assemblies)
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(t => t is not null).ToArray()!;
            }

            foreach (var type in types)
            {
                if (type.IsClass && !type.IsAbstract && !type.IsNested && !typeof(Delegate).IsAssignableFrom(type) && !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
                {
                    yield return type;
                }
            }
        }
    }

    private static string StripArity(string name)
    {
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        return tick < 0 ? name : name[..tick];
    }
}
