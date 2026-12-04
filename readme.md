# Nova.DI

[![build](https://github.com/Juba-Loudahi/Nova/actions/workflows/build.yml/badge.svg)](https://github.com/Juba-Loudahi/Nova/actions/workflows/build.yml)
![.NET 8 | 10](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)

Un container d'injection de dépendances pour .NET, écrit de zéro pour comprendre comment
fonctionne `Microsoft.Extensions.DependencyInjection`, puis enrichi d'une validation et de
diagnostics actifs par défaut.

> [!NOTE]
> **Nova.DI est un projet d'apprentissage.** Il n'est pas publié sur NuGet et n'a pas été utilisé
> en production. Pour une vraie application, utilisez `Microsoft.Extensions.DependencyInjection`.

## Pourquoi ce projet

J'utilise l'injection de dépendances tous les jours avec ASP.NET Core, mais le container lui-même
est toujours resté une boîte noire pour moi. Nova.DI est ma façon de comprendre comment il
fonctionne vraiment, en en écrivant un moi-même, inspiré de `Microsoft.Extensions.DependencyInjection`.

J'ai commencé par les bases (enregistrement, les trois durées de vie, les scopes, la libération des
ressources) en suivant la même conception que le container de Microsoft : chaque enregistrement
devient un *call site*, un petit plan qui décrit comment construire le service, puis ce plan est
validé et exécuté. Une fois que tout fonctionnait et passait les tests de spécification officiels
de Microsoft, je m'en suis servi pour explorer les problèmes rencontrés sur de vrais projets :
dépendances captives, fuites mémoire dues aux transients jetables, et erreurs de configuration qui
n'apparaissent qu'en production.

## Ce que Nova.DI ajoute au container de Microsoft

Nova.DI respecte le même contrat que `Microsoft.Extensions.DependencyInjection` : il passe la suite
de tests de spécification officielle de Microsoft (375 tests sur les trois moteurs de résolution),
plus 324 tests unitaires qui lui sont propres. En plus de cela :

- **Validation activée par défaut.** `ValidateOnBuild` et `ValidateScopes` sont actifs dans tous
  les environnements, alors que le container de Microsoft ne les active que dans l'environnement
  `Development` d'ASP.NET Core. Tous les enregistrements cassés sont signalés au démarrage, dans une
  seule `AggregateException`.
- **Exceptions typées, avec le correctif à appliquer.** Au lieu d'une simple
  `InvalidOperationException`, Nova.DI lève `CaptiveDependencyException`,
  `CircularDependencyException` (avec le chemin complet des dépendances), `ScopeValidationException`
  ou `ResolutionException`. Elles dérivent toutes d'`InvalidOperationException`, donc les blocs
  `catch` existants continuent de fonctionner, et chaque message explique comment corriger le
  problème.
- **Des problèmes que le container de Microsoft ne détecte pas, même avec la validation :**
  - un singleton qui conserve un transient (règle `NOVA005`) ;
  - un cycle caché dans des fabriques lambda : Nova.DI lève une exception rattrapable, alors
    qu'avec Microsoft la résolution ne se termine jamais et le processus doit être tué ;
  - des transients jetables résolus depuis le provider racine, qui restent en mémoire jusqu'à
    l'arrêt : ils sont signalés (`NOVA009` et un événement `EventSource`), ou refusés avec
    `ServiceProviderOptions.Strict` ;
  - un `Dispose()` synchrone sur un scope qui contient un service seulement `IAsyncDisposable` :
    Nova.DI libère quand même tous les autres services avant de lever l'exception.
- **Décorateurs intégrés.** `services.Decorate<IOrderService, LoggingOrderService>()`, y compris
  pour les services à clé et les génériques ouverts, sans bibliothèque tierce.
- **Scan d'assemblies.** Attributs `[Service]` et `[Decorator]` (`AddAttributedServices`),
  conventions de nommage `IFoo -> Foo` (`AddByConvention`) et `AddImplementationsOf<T>()`.
- **Choix explicite du constructeur.** `[InjectionConstructor]` désigne le constructeur à utiliser.
  Quand deux constructeurs sont aussi valides l'un que l'autre, l'erreur cite les deux au lieu d'en
  choisir un en silence.
- **Une API de diagnostic** sur `provider.Diagnostics` : analyse statique avec dix règles, arbres de
  dépendances, export Graphviz et Mermaid, statistiques d'exécution, et un `EventSource` `Nova-DI`
  que l'on peut enregistrer avec `dotnet-trace`.
- **Choix du moteur de résolution** via des options publiques (le container de Microsoft garde ce
  choix interne) :

  | Mode | Fonctionnement | Quand l'utiliser |
  |---|---|---|
  | `Dynamic` (défaut) | Interprète le plan, puis le compile en arrière-plan après quelques appels | Usage général |
  | `Compiled` | Compile chaque plan en délégué dès le premier appel | Chemins critiques, quand le temps de démarrage importe peu |
  | `Runtime` | Interprète le plan par réflexion, sans jamais compiler | Débogage, pour suivre la résolution pas à pas |

### Erreurs courantes, testées sur les deux containers

Le projet `benchmarks/Nova.DI.Comparison` exécute douze erreurs courantes contre chaque
configuration et enregistre ce qui se passe réellement :

![Bilan de robustesse par configuration : Microsoft par défaut 0/12, Microsoft validé 6/12, Nova.DI 8/12, Nova.DI Strict 8/12](docs/images/dashboard-robustness.png)

| Scénario | Microsoft (défaut) | Microsoft (validé) | Nova.DI (défaut) | Nova.DI (Strict) |
|---|---|---|---|---|
| Dépendance captive (singleton -> scoped) | bug silencieux | au démarrage | au démarrage | au démarrage |
| Dépendance captive indirecte (singleton -> transient -> scoped) | bug silencieux | au démarrage | au démarrage | au démarrage |
| Service scoped résolu depuis le provider racine | bug silencieux | à la première résolution | à la première résolution | à la première résolution |
| Transient capturé par un singleton | bug silencieux | bug silencieux | **signalé** | **signalé** |
| Enregistrement manquant | à la première résolution | au démarrage | au démarrage | au démarrage |
| Plusieurs erreurs de configuration (nombre trouvé au premier lancement) | 1 | 4 | 4 | 4 |
| Constructeurs ambigus | à la première résolution | au démarrage | au démarrage | au démarrage |
| Cycle de constructeurs | à la première résolution | au démarrage | au démarrage | au démarrage |
| Cycle caché dans des fabriques | **processus bloqué** | **processus bloqué** | à la première résolution | à la première résolution |
| Transient jetable résolu 20 000 fois depuis le provider racine | fuite silencieuse | fuite silencieuse | **signalé** | **refusé** |
| `Dispose()` avec un service seulement asynchrone | autres services non libérés | autres services non libérés | **géré** | **géré** |
| Décorateurs | non supporté | non supporté | **supporté** | **supporté** |

Avec la validation activée, le container de Microsoft détecte la moitié de ces erreurs (6 sur 12).
Nova.DI valide dans tous les environnements et couvre en plus les cinq lignes en gras.

## Performance

En modes `Dynamic` et `Compiled`, Nova.DI résout les services à la même vitesse que le container de
Microsoft et alloue la même mémoire (8 octets de plus par scope de requête). Selon le scénario, le
mode `Dynamic` va de 8 % plus rapide (service à clé) à 20 % plus lent (fabrique). Le mode `Runtime`
est 2 à 7 fois plus lent sur les graphes plus grands : c'est le coût de l'interprétation par
réflexion.

Temps moyen par résolution, mesuré avec BenchmarkDotNet (plus bas = mieux) :

| Scénario | `new` (à la main) | Microsoft | Nova Dynamic | Nova Compiled | Nova Runtime | Dynamic / Microsoft |
|---|---:|---:|---:|---:|---:|---:|
| Singleton | 1,3 ns | 7,9 ns | 9,1 ns | 9,4 ns | 12,8 ns | ×1,15 |
| Scope de requête (créer, résoudre 7 nœuds, détruire) | 40,3 ns | 291,3 ns | 292,9 ns | 290,7 ns | 592,7 ns | ×1,01 |
| Scoped, déjà en cache | 1,5 ns | 40,0 ns | 43,5 ns | 41,8 ns | 47,7 ns | ×1,09 |
| `IEnumerable` de 5 | 35,7 ns | 42,5 ns | 42,2 ns | 39,9 ns | 210,4 ns | ×0,99 |
| Générique ouvert | 8,5 ns | 15,9 ns | 18,0 ns | 18,1 ns | 58,7 ns | ×1,13 |
| Graphe profond (21 nœuds) | 89,7 ns | 103,9 ns | 108,8 ns | 99,9 ns | 698,0 ns | ×1,05 |
| Service à clé | 5,6 ns | 20,5 ns | 18,8 ns | 20,4 ns | 35,3 ns | ×0,92 |
| Fabrique lambda | 13,4 ns | 34,5 ns | 41,4 ns | 44,6 ns | 41,3 ns | ×1,20 |

*BenchmarkDotNet 0.15.8, .NET 10.0.12, Windows 11, Intel Core i5-1335U (portable), x64.*

![Temps moyen par scénario pour Nova Dynamic, Microsoft et Nova Compiled, avec le coût d'un new écrit à la main en pointillé](docs/images/dashboard-performance.png)

### Démarrage

Construction d'un container de 500 enregistrements, puis résolution des 500 via `IEnumerable` :

| | Valide | Construction | Construction + 1re résolution | Résolutions suivantes |
|---|:---:|---:|---:|---:|
| Microsoft | non | 0,06 ms | 0,36 ms | 3,4 µs |
| Microsoft (validé) | oui | 0,80 ms | 0,80 ms | 5,0 µs |
| Nova Dynamic | oui | 0,51 ms | 0,71 ms | 5,2 µs |
| Nova Compiled | oui | 0,76 ms | 15,44 ms | 4,0 µs |
| Nova Runtime | oui | 0,39 ms | 0,46 ms | 68,4 µs |

*Mesuré avec le harnais de comparaison (profil complet) sur la même machine.*

![Démarrage avec 500 enregistrements : construction, construction plus première résolution, et résolutions suivantes pour chaque configuration](docs/images/dashboard-startup.png)

## Limites par rapport au container de Microsoft

- **Pas éprouvé en production.** Un seul auteur, pas d'utilisateurs réels, pas publié sur NuGet, et
  l'API peut encore changer.
- **Pas plus rapide.** La vitesse de résolution est la même que celle du container de Microsoft.
  Les singletons, les fabriques et les génériques ouverts sont 10 à 20 % plus lents.
- **Démarrage plus lent que Microsoft par défaut.** La validation est toujours active, donc la
  construction est environ huit fois plus lente que celle de Microsoft sans validation (moins d'une
  milliseconde pour 500 enregistrements). Le mode `Compiled` paie en plus la compilation de tous les
  résolveurs au premier appel (environ 15 ms pour 500).
- **Pas de trimming ni de Native AOT.** Nova.DI repose sur la réflexion et sur la compilation de
  `System.Linq.Expressions`, et il est marqué `IsTrimmable=false`. Le container de Microsoft est
  annoté pour le trimming et fonctionne en Native AOT.
- **Sa propre API d'enregistrement.** Nova.DI a son propre `IServiceCollection`. Les bibliothèques
  qui s'enregistrent dans la collection de Microsoft passent par `Nova.DI.Interop`, qui convertit
  leurs enregistrements quand l'hôte construit le container.
- **Les tests de spécification de Microsoft passent avec la validation désactivée.** La suite
  utilise des schémas que la validation par défaut de Nova.DI refuse : les tests s'exécutent donc
  avec `ValidateOnBuild` et `ValidateScopes` désactivés.
- **Les fabriques lambda restent opaques.** Comme dans le container de Microsoft, un service
  enregistré avec une fabrique n'est vérifié qu'à sa première résolution (Nova.DI le signale avec
  `NOVA010`).

## Démarrer

Il faut le SDK .NET 10 (voir `global.json`). Les bibliothèques ciblent `net8.0` et `net10.0`.

```bash
git clone https://github.com/Juba-Loudahi/Nova.git
cd Nova
dotnet build Nova.DI.slnx
dotnet test tests/Nova.DI.Tests
dotnet test tests/Nova.DI.Specification.Tests
```

Nova.DI n'est pas sur NuGet : référencez directement les projets.

```bash
dotnet add <votre-projet> reference src/Nova.DI/Nova.DI.csproj
dotnet add <votre-projet> reference src/Nova.DI.Interop/Nova.DI.Interop.csproj   # pour ASP.NET Core
```

### Utilisation autonome

```csharp
using Nova.DI;

var services = new ServiceCollection();
services.AddSingleton<IClock, SystemClock>();
services.AddScoped<AppDbContext>();
services.AddScoped<IOrderRepository, SqlOrderRepository>();
services.AddTransient<IOrderService, OrderService>();
services.Decorate<IOrderService, LoggingOrderService>();
services.AddKeyedSingleton<INotifier, EmailNotifier>("email");

// Tous les enregistrements sont validés ici : une dépendance captive, un cycle ou une
// dépendance manquante font échouer BuildServiceProvider() avant le démarrage de l'application.
await using var provider = services.BuildServiceProvider();

await using var scope = provider.CreateScope();
var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
```

Les options se règlent avec des préréglages (`ServiceProviderOptions.Strict`,
`ServiceProviderOptions.Permissive`) ou avec un builder :

```csharp
var provider = services.BuildServiceProvider(options => options
    .UseMode(ResolverMode.Compiled)
    .OnRootDisposableTransient(RootDisposableTransientPolicy.Throw));
```

### ASP.NET Core

```csharp
using Nova.DI.Interop;

var builder = WebApplication.CreateBuilder(args);

// Remplace le container par défaut. Les enregistrements propres à Nova.DI vont dans le callback.
builder.UseNovaDI(configure: container =>
    Nova.DI.ServiceCollectionDecorationExtensions.Decorate<IOrderService, TimedOrderService>(container));

builder.Services.AddControllers();
builder.Services.AddScoped<IOrderStore, InMemoryOrderStore>();
builder.Services.AddTransient<IOrderService, OrderService>();
```

Dans une application configurée avec `UseNovaDI()`, `services.GetNovaContainer()` renvoie le
container Nova.DI qui se trouve derrière l'`IServiceProvider` de l'application, par exemple pour
exposer les diagnostics sur un endpoint (voir `samples/Nova.DI.Samples.WebApi`).

### Diagnostics

```csharp
foreach (var finding in provider.Diagnostics.Analyze())
{
    Console.WriteLine($"[{finding.Severity}] {finding.Code} {finding.Service}: {finding.Message}");
}

DependencyNode tree = provider.Diagnostics.DescribeDependencyTree(typeof(IOrderService));
string mermaid = provider.Diagnostics.ExportMermaid();   // ou ExportGraphviz()
ContainerStatistics stats = provider.Diagnostics.GetStatistics();
```

![DescribeDependencyTree(typeof(IOrderService)) : le décorateur, des repositories scoped qui partagent un DbContext, une collection de validateurs et une passerelle à clé](docs/images/dashboard-dependency-tree.png)

| Code | Gravité | Problème détecté |
|---|---|---|
| `NOVA001` | Erreur | Dépendance manquante |
| `NOVA002` | Erreur | Dépendance circulaire |
| `NOVA003` | Erreur | Dépendance captive |
| `NOVA004` | Erreur | Aucun constructeur utilisable, ou constructeurs ambigus |
| `NOVA005` | Avertissement | Transient capturé par un singleton |
| `NOVA006` | Info | Transient jetable |
| `NOVA007` | Info | Enregistrement masqué par un enregistrement plus récent |
| `NOVA008` | Avertissement | Service seulement `IAsyncDisposable` |
| `NOVA009` | Avertissement | Transient jetable résolu depuis le provider racine |
| `NOVA010` | Info | Singleton enregistré avec une fabrique |

`Analyze()` sur l'exemple « boutique mal configurée » du dashboard, qui ajoute sept erreurs
courantes : tous les problèmes sont signalés en une fois, avec le chemin et le correctif à appliquer.

![Analyse statique d'un container mal configuré : quatre erreurs, deux avertissements et deux infos, chacun avec son correctif](docs/images/dashboard-diagnostics.png)

## Fonctionnement

```mermaid
graph LR
    A[ServiceCollection] --> B[CallSiteFactory<br/>choix du constructeur,<br/>génériques ouverts, décorateurs]
    B --> C[CallSiteValidator<br/>dépendances captives,<br/>scopes, cycles]
    C --> D{ResolverEngine}
    D --> E[Runtime<br/>réflexion]
    D --> F[Compiled<br/>arbres d'expressions]
    D --> G[Dynamic<br/>runtime, puis compilé<br/>en arrière-plan]
    E & F & G --> H[ServiceAccessor<br/>mis en cache par type de service]
    H --> I[ServiceScope<br/>cache d'instances, libération]
```

1. **Planification.** `CallSiteFactory` transforme chaque enregistrement en call site : quel
   constructeur appeler, quelles dépendances lui passer, et où l'instance est mise en cache (racine,
   scope ou nulle part).
2. **Validation.** `CallSiteValidator` parcourt le graphe des call sites pour trouver les
   dépendances captives et les services scoped atteignables depuis le provider racine. Les cycles
   sont détectés pendant la planification.
3. **Résolution.** Le moteur choisi transforme chaque call site en résolveur. `ServiceProvider`
   garde un `ServiceAccessor` par type de service : le plan n'est construit qu'une fois.
4. **Scopes.** Chaque `ServiceScope` met en cache ses instances scoped et les libère, de façon
   synchrone ou asynchrone, dans l'ordre inverse de leur création.

## Organisation du dépôt

```
src/
  Nova.DI.Abstractions/            API d'enregistrement : ServiceCollection, descripteurs, attributs, exceptions
  Nova.DI/                         le container : planification, validation, moteurs, scopes, diagnostics
  Nova.DI.Interop/                 intégration Generic Host et ASP.NET Core
tests/
  Nova.DI.Tests/                   tests unitaires, exécutés sur chaque moteur de résolution
  Nova.DI.Specification.Tests/     suite de spécification officielle de Microsoft
benchmarks/
  Nova.DI.Benchmarks/              suites BenchmarkDotNet
  Nova.DI.Comparison/              harnais de comparaison et scénarios d'erreurs courantes
samples/
  Nova.DI.Samples.Console/         utilisation autonome et diagnostics
  Nova.DI.Samples.WebApi/          intégration ASP.NET Core
tools/
  Nova.DI.Dashboard/               dashboard local : benchmarks, scénarios et diagnostics
```

## Lancer les benchmarks et le dashboard

```bash
# BenchmarkDotNet (plusieurs minutes)
dotnet run -c Release --project benchmarks/Nova.DI.Benchmarks -- --filter "*ContainerBenchmarks*"

# Harnais de comparaison, plus rapide
dotnet run -c Release --project benchmarks/Nova.DI.Benchmarks -- --quick

# Dashboard, sur http://localhost:5010
dotnet run -c Release --project tools/Nova.DI.Dashboard

# Exporter le dashboard en fichier HTML autonome
dotnet run -c Release --project tools/Nova.DI.Dashboard -- --export artifacts/nova-di-dashboard.html --profile quick
```

Le dashboard récupère automatiquement les résultats BenchmarkDotNet et les rapports de tests. Le
workflow de CI l'exporte aussi comme artefact de build.
