using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Comparison;

public enum ContenderKind
{
    Manual,
    Microsoft,
    MicrosoftValidated,
    NovaRuntime,
    NovaCompiled,
    NovaDynamic,
    NovaStrict,
}

public sealed record BuiltContainer(IServiceProvider Root, Func<(IServiceProvider Provider, IDisposable Scope)> CreateScope, IDisposable Owner)
{
    public object? Resolve(Type type) => Root.GetService(type);
}

public sealed class Contender
{
    private readonly Func<Registrations, BuiltContainer> _build;

    private Contender(ContenderKind kind, string name, string description, string family, Func<Registrations, BuiltContainer> build)
    {
        Kind = kind;
        Name = name;
        Description = description;
        Family = family;
        _build = build;
    }

    public ContenderKind Kind { get; }

    public string Name { get; }

    public string Description { get; }

    public string Family { get; }

    public bool IsNova => Family == "Nova.DI";

    public static Contender Microsoft { get; } = new(
        ContenderKind.Microsoft,
        "Microsoft",
        "Microsoft.Extensions.DependencyInjection avec les options par défaut (ASP.NET Core en production).",
        "Microsoft",
        r => BuildMicrosoft(r, validate: false));

    public static Contender MicrosoftValidated { get; } = new(
        ContenderKind.MicrosoftValidated,
        "Microsoft (validated)",
        "Microsoft.Extensions.DependencyInjection avec ValidateOnBuild et ValidateScopes (ASP.NET Core en développement).",
        "Microsoft",
        r => BuildMicrosoft(r, validate: true));

    public static Contender NovaRuntime { get; } = new(
        ContenderKind.NovaRuntime,
        "Nova Runtime",
        "Nova.DI interprète ses plans par réflexion.",
        "Nova.DI",
        r => BuildNova(r, new ServiceProviderOptions { Mode = ResolverMode.Runtime }));

    public static Contender NovaCompiled { get; } = new(
        ContenderKind.NovaCompiled,
        "Nova Compiled",
        "Nova.DI compile chaque plan en code natif dès la première utilisation.",
        "Nova.DI",
        r => BuildNova(r, new ServiceProviderOptions { Mode = ResolverMode.Compiled }));

    public static Contender NovaDynamic { get; } = new(
        ContenderKind.NovaDynamic,
        "Nova Dynamic",
        "Nova.DI par défaut : interprété d'abord, compilé en arrière-plan dès qu'un service est sollicité.",
        "Nova.DI",
        r => BuildNova(r, ServiceProviderOptions.Default));

    public static Contender NovaStrict { get; } = new(
        ContenderKind.NovaStrict,
        "Nova Strict",
        "Nova.DI avec ServiceProviderOptions.Strict : les transients jetables ne peuvent pas être résolus depuis la racine.",
        "Nova.DI",
        r => BuildNova(r, ServiceProviderOptions.Strict));

    public static IReadOnlyList<Contender> Performance { get; } = [Microsoft, NovaRuntime, NovaCompiled, NovaDynamic];

    public static IReadOnlyList<Contender> Safety { get; } = [Microsoft, MicrosoftValidated, NovaDynamic, NovaStrict];

    public BuiltContainer Build(Registrations registrations) => _build(registrations);

    private static BuiltContainer BuildMicrosoft(Registrations registrations, bool validate)
    {
        var provider = Ms.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(
            registrations.ToMicrosoft(),
            new Ms.ServiceProviderOptions { ValidateOnBuild = validate, ValidateScopes = validate });
        var factory = (Ms.IServiceScopeFactory)provider.GetService(typeof(Ms.IServiceScopeFactory))!;
        return new BuiltContainer(
            provider,
            () =>
            {
                var scope = factory.CreateScope();
                return (scope.ServiceProvider, scope);
            },
            provider);
    }

    private static BuiltContainer BuildNova(Registrations registrations, ServiceProviderOptions options)
    {
        var provider = registrations.ToNova().BuildServiceProvider(options);
        return new BuiltContainer(
            provider,
            () =>
            {
                var scope = provider.CreateScope();
                return (scope.ServiceProvider, scope);
            },
            provider);
    }
}
