using Nova.DI.Internal;

namespace Nova.DI;

public sealed class CaptiveDependencyException : DependencyInjectionException
{
    public CaptiveDependencyException(Type singleton, Type scoped)
        : base(BuildMessage(singleton, scoped))
    {
        SingletonService = singleton;
        ScopedService = scoped;
    }

    public Type SingletonService { get; }

    public Type ScopedService { get; }

    private static string BuildMessage(Type singleton, Type scoped)
    {
        ArgumentNullException.ThrowIfNull(singleton);
        ArgumentNullException.ThrowIfNull(scoped);
        var singletonName = TypeNames.Of(singleton);
        return $"Captive dependency: the singleton '{singletonName}' depends (directly or not) on the scoped service '{TypeNames.Of(scoped)}', which would then outlive its scope. Make '{singletonName}' scoped, or inject IServiceScopeFactory and create a scope per operation.";
    }
}
