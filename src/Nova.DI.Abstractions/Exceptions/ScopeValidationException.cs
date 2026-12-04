using Nova.DI.Internal;

namespace Nova.DI;

public sealed class ScopeValidationException : DependencyInjectionException
{
    public ScopeValidationException(string message)
        : base(message)
    {
    }

    public static ScopeValidationException ResolvedFromRoot(Type requested, Type scoped)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(scoped);
        if (requested == scoped)
        {
            return new ScopeValidationException(
                $"The scoped service '{TypeNames.Of(scoped)}' cannot be resolved from the root provider: it would silently become a singleton. Create a scope first (provider.CreateScope()) and resolve it from scope.ServiceProvider.");
        }

        return new ScopeValidationException(
            $"'{TypeNames.Of(requested)}' cannot be resolved from the root provider because it depends on the scoped service '{TypeNames.Of(scoped)}'. Create a scope first (provider.CreateScope()) and resolve it from scope.ServiceProvider.");
    }

    public static ScopeValidationException DisposableTransientFromRoot(Type implementation)
    {
        ArgumentNullException.ThrowIfNull(implementation);
        return new ScopeValidationException(
            $"The disposable transient '{TypeNames.Of(implementation)}' was resolved from the root provider: the container must keep it alive until the application stops, which leaks memory on every resolution. Resolve it from a scope instead.");
    }
}
