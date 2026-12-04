using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Interop;

internal static class DescriptorConverter
{
    public static ServiceDescriptor Convert(Ms.ServiceDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var lifetime = Convert(descriptor.Lifetime);
        if (descriptor.IsKeyedService)
        {
            var key = ToNovaKey(descriptor.ServiceKey);
            if (descriptor.KeyedImplementationInstance is not null)
            {
                return ServiceDescriptor.KeyedInstance(descriptor.ServiceType, key, descriptor.KeyedImplementationInstance);
            }

            if (descriptor.KeyedImplementationFactory is not null)
            {
                var factory = descriptor.KeyedImplementationFactory;
                return ServiceDescriptor.KeyedFactory(descriptor.ServiceType, key, (provider, serviceKey) => factory(provider, ToMsKey(serviceKey)), lifetime);
            }

            return ServiceDescriptor.DescribeKeyed(descriptor.ServiceType, key, descriptor.KeyedImplementationType!, lifetime);
        }

        if (descriptor.ImplementationInstance is not null)
        {
            return ServiceDescriptor.Instance(descriptor.ServiceType, descriptor.ImplementationInstance);
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return ServiceDescriptor.Factory(descriptor.ServiceType, descriptor.ImplementationFactory, lifetime);
        }

        return ServiceDescriptor.Describe(descriptor.ServiceType, descriptor.ImplementationType!, lifetime);
    }

    public static ServiceLifetime Convert(Ms.ServiceLifetime lifetime) => lifetime switch
    {
        Ms.ServiceLifetime.Singleton => ServiceLifetime.Singleton,
        Ms.ServiceLifetime.Scoped => ServiceLifetime.Scoped,
        Ms.ServiceLifetime.Transient => ServiceLifetime.Transient,
        _ => throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "Unknown service lifetime."),
    };

    public static object? ToNovaKey(object? key)
        => ReferenceEquals(key, Ms.KeyedService.AnyKey) ? KeyedService.AnyKey : key;

    public static object? ToMsKey(object? key)
        => ReferenceEquals(key, KeyedService.AnyKey) ? Ms.KeyedService.AnyKey : key;
}
