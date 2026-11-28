using Nova.DI.Comparison.Safety;

namespace Nova.DI.Comparison;

public enum OutcomeKind
{
    DetectedAtBuild,
    DetectedAtResolution,
    Reported,
    Handled,
    SilentBug,
    NotSupported,
    ProcessCrash,
}

public sealed record ScenarioOutcome(OutcomeKind Kind, string Summary, string? ExceptionType = null, string? Message = null, double? Metric = null);

public sealed class SafetyScenario
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Category { get; init; }

    public required string Description { get; init; }

    public required string Impact { get; init; }

    public string? MetricLabel { get; init; }

    public bool RequiresIsolatedProcess { get; init; }

    public required Func<Contender, ScenarioOutcome> Run { get; init; }
}

public static class SafetyCatalog
{
    public static IReadOnlyList<SafetyScenario> All { get; } =
    [
        new()
        {
            Id = "captive",
            Title = "Dépendance captive",
            Category = "Durées de vie",
            Description = "Un singleton ProductCache reçoit la DbSession scoped de la première requête.",
            Impact = "Toutes les requêtes suivantes utilisent une DbSession détruite, ou partagée entre threads.",
            Run = SafetyChecks.Captive,
        },
        new()
        {
            Id = "captive-indirect",
            Title = "Dépendance captive indirecte",
            Category = "Durées de vie",
            Description = "Singleton Reporter -> transient Formatter -> scoped DbSession.",
            Impact = "Le même bug, caché un niveau plus bas.",
            Run = SafetyChecks.IndirectCaptive,
        },
        new()
        {
            Id = "scoped-root",
            Title = "Service scoped résolu depuis la racine",
            Category = "Durées de vie",
            Description = "provider.GetService<DbSession>() hors de tout scope.",
            Impact = "Le service scoped devient silencieusement un singleton pour tout le processus.",
            Run = SafetyChecks.ScopedFromRoot,
        },
        new()
        {
            Id = "transient-in-singleton",
            Title = "Transient capturé par un singleton",
            Category = "Durées de vie",
            Description = "Un singleton conserve un transient qui n'est pas thread-safe.",
            Impact = "Le transient vit pour toujours et est partagé par toutes les requêtes concurrentes.",
            Run = SafetyChecks.TransientInSingleton,
        },
        new()
        {
            Id = "missing",
            Title = "Enregistrement manquant",
            Category = "Configuration",
            Description = "OrderService a besoin d'IOrderRepository, jamais enregistré.",
            Impact = "Sans validation, l'erreur n'apparaît qu'à la première requête qui passe par ce code.",
            Run = SafetyChecks.Missing,
        },
        new()
        {
            Id = "multiple-errors",
            Title = "Plusieurs erreurs de configuration",
            Category = "Configuration",
            Description = "Une dépendance manquante, un cycle et une dépendance captive dans la même application.",
            Impact = "Combien d'erreurs on découvre à chaque exécution.",
            MetricLabel = "erreurs signalées au premier lancement",
            Run = SafetyChecks.MultipleErrors,
        },
        new()
        {
            Id = "ambiguous",
            Title = "Constructeurs ambigus",
            Category = "Configuration",
            Description = "Deux constructeurs satisfiables de même longueur, aucun n'incluant l'autre.",
            Impact = "Le constructeur utilisé ne doit jamais dépendre de l'ordre renvoyé par la réflexion.",
            Run = SafetyChecks.Ambiguous,
        },
        new()
        {
            Id = "cycle",
            Title = "Cycle de constructeurs",
            Category = "Cycles",
            Description = "A(B) and B(A).",
            Impact = "Aucun ordre de construction n'existe.",
            Run = SafetyChecks.ConstructorCycle,
        },
        new()
        {
            Id = "factory-cycle",
            Title = "Cycle caché dans des fabriques",
            Category = "Cycles",
            Description = "Deux fabriques transient qui se résolvent mutuellement : invisible à toute analyse statique.",
            Impact = "Une StackOverflowException ne se rattrape pas : elle tue tout le processus.",
            RequiresIsolatedProcess = true,
            Run = SafetyChecks.FactoryCycle,
        },
        new()
        {
            Id = "root-disposable-leak",
            Title = "Transient jetable résolu depuis la racine",
            Category = "Ressources",
            Description = "Un transient IDisposable résolu 20 000 fois depuis le provider racine.",
            Impact = "Chaque instance reste en vie jusqu'à l'arrêt : une fuite mémoire sans limite.",
            MetricLabel = "instances maintenues en vie",
            Run = SafetyChecks.RootDisposableLeak,
        },
        new()
        {
            Id = "async-dispose",
            Title = "Dispose synchrone d'un service seulement asynchrone",
            Category = "Ressources",
            Description = "Un scope contenant un service seulement IAsyncDisposable et un IDisposable classique est détruit avec Dispose().",
            Impact = "Si la libération s'arrête à la première erreur, les autres ressources ne sont jamais libérées.",
            Run = SafetyChecks.AsyncDispose,
        },
        new()
        {
            Id = "decorator",
            Title = "Décorateurs",
            Category = "Fonctionnalités",
            Description = "Envelopper IGreeter avec un décorateur enregistré dans le container.",
            Impact = "Préoccupations transverses (cache, logs, réessais) sans toucher la classe décorée.",
            Run = SafetyChecks.Decorator,
        },
    ];
}
