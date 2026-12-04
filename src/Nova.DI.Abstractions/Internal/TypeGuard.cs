namespace Nova.DI.Internal;

internal static class TypeGuard
{
    public static void EnsureValidImplementation(Type serviceType, Type implementationType)
    {
        if (implementationType.IsAbstract || implementationType.IsInterface)
        {
            throw new ArgumentException(
                $"'{TypeNames.Of(implementationType)}' is abstract or an interface and cannot be instantiated as an implementation of '{TypeNames.Of(serviceType)}'.",
                nameof(implementationType));
        }

        if (serviceType.IsGenericTypeDefinition)
        {
            if (!implementationType.IsGenericTypeDefinition)
            {
                throw new ArgumentException(
                    $"The open generic service '{TypeNames.Of(serviceType)}' requires an open generic implementation, but '{TypeNames.Of(implementationType)}' is not one.",
                    nameof(implementationType));
            }

            if (serviceType.GetGenericArguments().Length != implementationType.GetGenericArguments().Length)
            {
                throw new ArgumentException(
                    $"'{TypeNames.Of(implementationType)}' and '{TypeNames.Of(serviceType)}' do not declare the same number of type parameters.",
                    nameof(implementationType));
            }

            if (!ImplementsOpenGeneric(implementationType, serviceType))
            {
                throw new ArgumentException(
                    $"'{TypeNames.Of(implementationType)}' does not implement '{TypeNames.Of(serviceType)}'.",
                    nameof(implementationType));
            }

            return;
        }

        if (implementationType.ContainsGenericParameters)
        {
            throw new ArgumentException(
                $"'{TypeNames.Of(implementationType)}' is an open generic type and cannot implement the closed service '{TypeNames.Of(serviceType)}'.",
                nameof(implementationType));
        }

        if (!serviceType.IsAssignableFrom(implementationType))
        {
            throw new ArgumentException(
                $"'{TypeNames.Of(implementationType)}' cannot be assigned to '{TypeNames.Of(serviceType)}'.",
                nameof(implementationType));
        }
    }

    internal static bool ImplementsOpenGeneric(Type implementation, Type openService)
    {
        if (openService.IsInterface)
        {
            foreach (var candidate in implementation.GetInterfaces())
            {
                if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == openService)
                {
                    return true;
                }
            }

            return false;
        }

        for (var current = implementation; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == openService)
            {
                return true;
            }
        }

        return false;
    }
}
