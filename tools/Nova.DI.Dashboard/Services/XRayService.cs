using Nova.DI.Dashboard.Sample;

namespace Nova.DI.Dashboard.Services;

public sealed class XRayService
{
    public IReadOnlyList<ContainerXRay> Samples()
    {
        using var healthy = ShopRegistrations.Healthy().BuildServiceProvider();
        using (var scope = healthy.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IOrderService>();
        }

        using var broken = ShopRegistrations.Misconfigured().BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false });
        broken.GetService<TempFile>();
        broken.GetService<TempFile>();

        return
        [
            Describe(
                "Boutique saine",
                "Repositories génériques ouverts, passerelles de paiement à clé, IEnumerable de validateurs et un décorateur : le plan que Nova.DI construit pour IOrderService.",
                healthy,
                typeof(IOrderService),
                withGraph: true),
            Describe(
                "Boutique mal configurée",
                "La même application avec sept erreurs classiques ajoutées. ValidateOnBuild refuserait de démarrer ; ici, Analyze() les signale toutes en une fois.",
                broken,
                null,
                withGraph: false),
        ];
    }

    public static ContainerXRay Describe(string name, string description, ServiceProvider provider, Type? root, bool withGraph)
    {
        var registrations = provider.Diagnostics.Registrations;
        var lifetimes = registrations
            .Where(d => !d.IsDecorator)
            .GroupBy(d => d.ImplementationInstance is not null ? "Instance" : d.Lifetime.ToString())
            .ToDictionary(g => g.Key, g => g.Count());
        if (registrations.Any(d => d.IsDecorator))
        {
            lifetimes["Decorator"] = registrations.Count(d => d.IsDecorator);
        }

        return new ContainerXRay(
            name,
            description,
            provider.Diagnostics.GetStatistics(),
            lifetimes,
            provider.Diagnostics.Analyze(),
            withGraph ? provider.Diagnostics.ExportMermaid() : null,
            root is null ? null : provider.Diagnostics.DescribeDependencyTree(root),
            [.. registrations.Select(d => d.ToString())]);
    }
}
