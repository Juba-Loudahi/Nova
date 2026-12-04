namespace Nova.DI.Internal;

internal abstract class ResolverEngine
{
    public abstract ResolverMode Mode { get; }

    public abstract ServiceAccessor CreateAccessor(ServiceCallSite callSite, Type? scopedDependency);

    public static ResolverEngine Create(ServiceProviderOptions options, ServiceScope root)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Mode switch
        {
            ResolverMode.Runtime => new RuntimeEngine(),
            ResolverMode.Compiled => new CompiledEngine(new ExpressionResolverBuilder(root)),
            ResolverMode.Dynamic => new DynamicEngine(new ExpressionResolverBuilder(root), options.CompilationThreshold),
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Mode, "Unknown resolver mode."),
        };
    }
}
