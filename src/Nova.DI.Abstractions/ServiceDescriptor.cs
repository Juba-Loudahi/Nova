using Nova.DI.Internal;

namespace Nova.DI;

public sealed class ServiceDescriptor
{
    private ServiceDescriptor(
        Type serviceType,
        object? serviceKey,
        ServiceLifetime lifetime,
        Type? implementationType,
        object? implementationInstance,
        Func<IServiceProvider, object?>? implementationFactory,
        Func<IServiceProvider, object?, object?>? keyedImplementationFactory,
        bool isDecorator)
    {
        ServiceType = serviceType;
        ServiceKey = serviceKey;
        Lifetime = lifetime;
        ImplementationType = implementationType;
        ImplementationInstance = implementationInstance;
        ImplementationFactory = implementationFactory;
        KeyedImplementationFactory = keyedImplementationFactory;
        IsDecorator = isDecorator;
    }

    public Type ServiceType { get; }

    public object? ServiceKey { get; }

    public bool IsKeyedService => ServiceKey is not null;

    public ServiceLifetime Lifetime { get; }

    public Type? ImplementationType { get; }

    public object? ImplementationInstance { get; }

    public Func<IServiceProvider, object?>? ImplementationFactory { get; }

    public Func<IServiceProvider, object?, object?>? KeyedImplementationFactory { get; }

    public bool IsDecorator { get; }

    public bool HasFactory => ImplementationFactory is not null || KeyedImplementationFactory is not null;

    public static ServiceDescriptor Describe(Type serviceType, Type implementationType, ServiceLifetime lifetime)
        => DescribeKeyed(serviceType, null, implementationType, lifetime);

    public static ServiceDescriptor DescribeKeyed(Type serviceType, object? serviceKey, Type implementationType, ServiceLifetime lifetime)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(implementationType);
        EnsureLifetime(lifetime);
        TypeGuard.EnsureValidImplementation(serviceType, implementationType);
        return new ServiceDescriptor(serviceType, serviceKey, lifetime, implementationType, null, null, null, false);
    }

    public static ServiceDescriptor Instance(Type serviceType, object instance)
        => KeyedInstance(serviceType, null, instance);

    public static ServiceDescriptor KeyedInstance(Type serviceType, object? serviceKey, object instance)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(instance);
        if (!serviceType.IsInstanceOfType(instance))
        {
            throw new ArgumentException(
                $"The instance of type '{TypeNames.Of(instance.GetType())}' cannot be registered as '{TypeNames.Of(serviceType)}'.",
                nameof(instance));
        }

        return new ServiceDescriptor(serviceType, serviceKey, ServiceLifetime.Singleton, null, instance, null, null, false);
    }

    public static ServiceDescriptor Factory(Type serviceType, Func<IServiceProvider, object?> factory, ServiceLifetime lifetime)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(factory);
        EnsureLifetime(lifetime);
        EnsureClosed(serviceType);
        return new ServiceDescriptor(serviceType, null, lifetime, null, null, factory, null, false);
    }

    public static ServiceDescriptor KeyedFactory(Type serviceType, object? serviceKey, Func<IServiceProvider, object?, object?> factory, ServiceLifetime lifetime)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(factory);
        EnsureLifetime(lifetime);
        EnsureClosed(serviceType);
        return new ServiceDescriptor(serviceType, serviceKey, lifetime, null, null, null, factory, false);
    }

    public static ServiceDescriptor Decorator(Type serviceType, Type decoratorType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        ArgumentNullException.ThrowIfNull(decoratorType);
        TypeGuard.EnsureValidImplementation(serviceType, decoratorType);
        return new ServiceDescriptor(serviceType, serviceKey, ServiceLifetime.Transient, decoratorType, null, null, null, true);
    }

    public override string ToString()
    {
        var service = TypeNames.Of(ServiceType);
        if (ServiceKey is not null)
        {
            service += $" [key: {ServiceKey}]";
        }

        if (IsDecorator)
        {
            return $"{service} -> decorated by {TypeNames.Of(ImplementationType!)}";
        }

        if (ImplementationInstance is not null)
        {
            return $"{service} -> instance ({Lifetime})";
        }

        if (HasFactory)
        {
            return $"{service} -> factory ({Lifetime})";
        }

        return $"{service} -> type {TypeNames.Of(ImplementationType!)} ({Lifetime})";
    }

    private static void EnsureLifetime(ServiceLifetime lifetime)
    {
        if (lifetime is not (ServiceLifetime.Singleton or ServiceLifetime.Scoped or ServiceLifetime.Transient))
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Unknown service lifetime.");
        }
    }

    private static void EnsureClosed(Type serviceType)
    {
        if (serviceType.ContainsGenericParameters)
        {
            throw new ArgumentException(
                $"A factory cannot be registered for the open generic service '{TypeNames.Of(serviceType)}': it cannot produce an instance for every possible type argument.",
                nameof(serviceType));
        }
    }
}
