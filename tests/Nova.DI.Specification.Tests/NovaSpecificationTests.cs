using Microsoft.Extensions.DependencyInjection.Specification;
using Nova.DI.Interop;
using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Specification.Tests;

public sealed class NovaSpecificationTests : DependencyInjectionSpecificationTests
{
    protected override IServiceProvider CreateServiceProvider(Ms.IServiceCollection serviceCollection)
        => NovaServiceProviderFactory.Build(serviceCollection, SpecificationOptions.For(ResolverMode.Dynamic));
}

public sealed class NovaRuntimeSpecificationTests : DependencyInjectionSpecificationTests
{
    protected override IServiceProvider CreateServiceProvider(Ms.IServiceCollection serviceCollection)
        => NovaServiceProviderFactory.Build(serviceCollection, SpecificationOptions.For(ResolverMode.Runtime));
}

public sealed class NovaCompiledSpecificationTests : DependencyInjectionSpecificationTests
{
    protected override IServiceProvider CreateServiceProvider(Ms.IServiceCollection serviceCollection)
        => NovaServiceProviderFactory.Build(serviceCollection, SpecificationOptions.For(ResolverMode.Compiled));
}

public sealed class NovaKeyedSpecificationTests : KeyedDependencyInjectionSpecificationTests
{
    protected override IServiceProvider CreateServiceProvider(Ms.IServiceCollection collection)
        => NovaServiceProviderFactory.Build(collection, SpecificationOptions.For(ResolverMode.Dynamic));
}

public sealed class NovaCompiledKeyedSpecificationTests : KeyedDependencyInjectionSpecificationTests
{
    protected override IServiceProvider CreateServiceProvider(Ms.IServiceCollection collection)
        => NovaServiceProviderFactory.Build(collection, SpecificationOptions.For(ResolverMode.Compiled));
}

internal static class SpecificationOptions
{
    public static ServiceProviderOptions For(ResolverMode mode) => new()
    {
        Mode = mode,
        CompilationThreshold = 1,
        ValidateOnBuild = false,
        ValidateScopes = false,
    };
}
