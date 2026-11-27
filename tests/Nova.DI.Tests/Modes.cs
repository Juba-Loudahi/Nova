namespace Nova.DI.Tests;

public static class Modes
{
    public static TheoryData<ResolverMode> All { get; } = new()
    {
        ResolverMode.Runtime,
        ResolverMode.Compiled,
        ResolverMode.Dynamic,
    };

    public static ServiceProvider Build(IServiceCollection services, ResolverMode mode, bool validateOnBuild = true, bool validateScopes = true)
        => services.BuildServiceProvider(new ServiceProviderOptions
        {
            Mode = mode,
            CompilationThreshold = 1,
            ValidateOnBuild = validateOnBuild,
            ValidateScopes = validateScopes,
        });

    public static T Resolve<T>(IServiceProvider provider, int times = 3)
        where T : notnull
    {
        var result = provider.GetRequiredService<T>();
        for (var i = 1; i < times; i++)
        {
            result = provider.GetRequiredService<T>();
        }

        return result;
    }
}
