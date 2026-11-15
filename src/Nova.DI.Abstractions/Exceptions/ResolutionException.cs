using Nova.DI.Internal;

namespace Nova.DI;

public sealed class ResolutionException : DependencyInjectionException
{
    public ResolutionException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }

    public static ResolutionException NotRegistered(Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        var name = TypeNames.Of(serviceType);
        return new ResolutionException(
            $"No service of type '{name}' is registered. Register it at startup, for example: services.AddScoped<{name}, YourImplementation>().");
    }

    public static ResolutionException NotRegistered(Type serviceType, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        if (serviceKey is null)
        {
            return NotRegistered(serviceType);
        }

        var name = TypeNames.Of(serviceType);
        return new ResolutionException(
            $"No service of type '{name}' is registered with the key '{serviceKey}'. Register it at startup, for example: services.AddKeyedScoped<{name}, YourImplementation>(key).");
    }

    public static ResolutionException MissingDependency(Type dependency, Type consumer, string path)
    {
        ArgumentNullException.ThrowIfNull(dependency);
        ArgumentNullException.ThrowIfNull(consumer);
        var dependencyName = TypeNames.Of(dependency);
        return new ResolutionException(
            $"Unable to resolve '{dependencyName}', required by the constructor of '{TypeNames.Of(consumer)}'. Path: {path}. Make sure '{dependencyName}' is registered, or give the parameter a default value.");
    }

    public static ResolutionException MissingKeyedDependency(Type dependency, object? serviceKey, Type consumer, string path)
    {
        ArgumentNullException.ThrowIfNull(dependency);
        ArgumentNullException.ThrowIfNull(consumer);
        var dependencyName = TypeNames.Of(dependency);
        return new ResolutionException(
            $"Unable to resolve '{dependencyName}' with the key '{serviceKey}', required by the constructor of '{TypeNames.Of(consumer)}'. Path: {path}. Make sure '{dependencyName}' is registered with that key.");
    }

    public static ResolutionException NoPublicConstructor(Type implementationType)
    {
        ArgumentNullException.ThrowIfNull(implementationType);
        return new ResolutionException(
            $"'{TypeNames.Of(implementationType)}' has no public instance constructor. Add one, or register the service with a factory.");
    }

    public static ResolutionException NoSatisfiableConstructor(Type implementationType)
    {
        ArgumentNullException.ThrowIfNull(implementationType);
        return new ResolutionException(
            $"None of the public constructors of '{TypeNames.Of(implementationType)}' can be satisfied by the registered services. Register the missing dependencies, or mark the intended constructor with [InjectionConstructor].");
    }

    public static ResolutionException AmbiguousConstructors(Type implementationType, IEnumerable<string> candidates)
    {
        ArgumentNullException.ThrowIfNull(implementationType);
        return new ResolutionException(
            $"Several constructors of '{TypeNames.Of(implementationType)}' can be satisfied and none of them contains the parameters of all the others: {string.Join(" | ", candidates)}. Mark the intended one with [InjectionConstructor].");
    }

    public static ResolutionException MultipleInjectionConstructors(Type implementationType)
    {
        ArgumentNullException.ThrowIfNull(implementationType);
        return new ResolutionException(
            $"'{TypeNames.Of(implementationType)}' has more than one constructor marked with [InjectionConstructor]. Keep only one.");
    }

    public static ResolutionException GenericConstraintViolation(Type openImplementation, Type closedService, Exception inner)
    {
        ArgumentNullException.ThrowIfNull(openImplementation);
        ArgumentNullException.ThrowIfNull(closedService);
        return new ResolutionException(
            $"'{TypeNames.Of(openImplementation)}' cannot be closed to satisfy '{TypeNames.Of(closedService)}' because its generic constraints are not met.",
            inner);
    }

    public static ResolutionException AnyKeyResolution(Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        var name = TypeNames.Of(serviceType);
        return new ResolutionException(
            $"KeyedService.AnyKey cannot be used to resolve a single service of type '{name}'. Use it only to resolve an IEnumerable<{name}>.");
    }

    public static ResolutionException InvalidServiceKeyType(Type parameterType, Type consumer, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(parameterType);
        ArgumentNullException.ThrowIfNull(consumer);
        var keyType = serviceKey is null ? "null" : TypeNames.Of(serviceKey.GetType());
        return new ResolutionException(
            $"The [ServiceKey] parameter of '{TypeNames.Of(consumer)}' has type '{TypeNames.Of(parameterType)}', which cannot receive the key '{serviceKey}' of type '{keyType}'.");
    }

    public static ResolutionException OpenGenericRequested(Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        return new ResolutionException(
            $"'{TypeNames.Of(serviceType)}' is an open generic type and cannot be resolved. Ask for a closed constructed type instead.");
    }
}
