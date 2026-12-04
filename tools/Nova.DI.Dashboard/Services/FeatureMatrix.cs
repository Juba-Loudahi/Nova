namespace Nova.DI.Dashboard.Services;

public static class FeatureMatrix
{
    public static IReadOnlyList<FeatureRow> Rows { get; } =
    [
        new("Compatibilité", "Durées de vie, scopes plats, dernier enregistrement gagnant, IEnumerable<T>, génériques ouverts", "Oui", "Oui - suite de conformité officielle Microsoft", false),
        new("Compatibilité", "Services à clé, KeyedService.AnyKey, [FromKeyedServices], [ServiceKey]", "Oui", "Oui", false),
        new("Compatibilité", "Remplacement du container d'ASP.NET Core / Generic Host", "Natif", "builder.UseNovaDI()", false),
        new("Validation", "Validation au démarrage", "Activée seulement en Development", "Activée par défaut, partout", true),
        new("Validation", "Dépendances captives, cycles, dépendances manquantes", "Avec ValidateOnBuild + ValidateScopes", "Au Build, à travers transients et collections", false),
        new("Validation", "Messages d'erreur", "Type manquant + type en cours d'activation", "Quoi, chemin complet de résolution, correctif suggéré", true),
        new("Validation", "Exceptions typées", "InvalidOperationException", "CircularDependencyException (Path), CaptiveDependencyException…", true),
        new("Validation", "Transient capturé par un singleton", "Silencieux", "Avertissement NOVA005", true),
        new("Validation", "Transient jetable résolu depuis la racine (fuite)", "Silencieux", "Signalé (NOVA009) ou refusé en mode Strict", true),
        new("Ressources", "Libération qui continue après l'échec d'un Dispose", "S'arrête à la première erreur", "Tout est libéré, erreurs agrégées", true),
        new("Ressources", "Scopes IAsyncDisposable", "Via CreateAsyncScope()", "await using var scope = provider.CreateScope()", true),
        new("Composition", "Décorateurs (fermés et génériques ouverts)", "Non (bibliothèque tierce)", "services.Decorate<TService, TDecorator>()", true),
        new("Composition", "Enregistrement par attributs et conventions", "Non (bibliothèque tierce)", "[Service], [Decorator], AddByConvention, AddImplementationsOf", true),
        new("Composition", "Choix explicite du constructeur", "Non", "[InjectionConstructor]", true),
        new("Diagnostics", "Analyse statique de la configuration", "Non", "provider.Diagnostics.Analyze() - 10 codes NOVA0xx", true),
        new("Diagnostics", "Arbre de dépendances, export Graphviz et Mermaid", "Non", "DescribeDependencyTree, ExportGraphviz, ExportMermaid", true),
        new("Diagnostics", "Statistiques d'exécution", "Non", "Scopes, résolveurs compilés, instances, fuites", true),
        new("Diagnostics", "EventSource", "Microsoft-Extensions-DependencyInjection", "Nova-DI", false),
        new("Performance", "Moteurs de résolution", "Interprété puis IL émis (automatique)", "Runtime / Compiled / Dynamic au choix, compilation progressive par service", true),
        new("Performance", "Singletons inscrits en constantes dans le code compilé", "Oui", "Oui", false),
        new("Performance", "Index d'enregistrements figé (FrozenDictionary)", "Non", "Oui", true),
    ];
}
