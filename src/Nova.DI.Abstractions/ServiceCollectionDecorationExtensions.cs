namespace Nova.DI;

public static class ServiceCollectionDecorationExtensions
{
    public static IServiceCollection Decorate<TService, TDecorator>(this IServiceCollection services)
        where TService : class
        where TDecorator : class, TService
        => services.Decorate(typeof(TService), typeof(TDecorator));

    public static IServiceCollection Decorate(this IServiceCollection services, Type serviceType, Type decoratorType)
        => services.DecorateKeyed(serviceType, null, decoratorType);

    public static IServiceCollection DecorateKeyed<TService, TDecorator>(this IServiceCollection services, object? serviceKey)
        where TService : class
        where TDecorator : class, TService
        => services.DecorateKeyed(typeof(TService), serviceKey, typeof(TDecorator));

    public static IServiceCollection DecorateKeyed(this IServiceCollection services, Type serviceType, object? serviceKey, Type decoratorType)
    {
        ArgumentNullException.ThrowIfNull(services);
        var descriptor = ServiceDescriptor.Decorator(serviceType, decoratorType, serviceKey);
        if (!HasDecoratorParameter(decoratorType, serviceType))
        {
            throw new ArgumentException(
                $"The decorator '{decoratorType.Name}' must have a public constructor that receives the decorated '{serviceType.Name}'.",
                nameof(decoratorType));
        }

        services.Add(descriptor);
        return services;
    }

    private static bool HasDecoratorParameter(Type decoratorType, Type serviceType)
    {
        foreach (var constructor in decoratorType.GetConstructors())
        {
            foreach (var parameter in constructor.GetParameters())
            {
                var type = parameter.ParameterType;
                if (type == serviceType)
                {
                    return true;
                }

                if (serviceType.IsGenericTypeDefinition && type.IsGenericType && type.GetGenericTypeDefinition() == serviceType)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
