using System.Runtime.CompilerServices;

namespace Nova.DI.Comparison.Safety;

public static class SafetyChecks
{
    public static ScenarioOutcome Captive(Contender contender)
    {
        var registrations = new Registrations().Scoped<DbSession>().Singleton<ProductCache>();
        return Guard(contender, registrations, container =>
        {
            var (provider, scope) = container.CreateScope();
            var cache = (ProductCache)provider.GetService(typeof(ProductCache))!;
            scope.Dispose();
            return cache.Session.IsDisposed
                ? new ScenarioOutcome(OutcomeKind.SilentBug, "Le singleton garde une DbSession détruite : la requête suivante échouera avec ObjectDisposedException.")
                : new ScenarioOutcome(OutcomeKind.SilentBug, "La DbSession « scoped » a été promue silencieusement à la racine : une seule instance partagée par toutes les requêtes concurrentes, jamais libérée avant l'arrêt.");
        });
    }

    public static ScenarioOutcome IndirectCaptive(Contender contender)
    {
        var registrations = new Registrations().Scoped<DbSession>().Transient<Formatter>().Singleton<Reporter>();
        return Guard(contender, registrations, container =>
        {
            var (provider, scope) = container.CreateScope();
            var reporter = (Reporter)provider.GetService(typeof(Reporter))!;
            scope.Dispose();
            return reporter.Formatter.Session.IsDisposed
                ? new ScenarioOutcome(OutcomeKind.SilentBug, "Le singleton atteint une DbSession détruite via sa dépendance transient.")
                : new ScenarioOutcome(OutcomeKind.SilentBug, "La DbSession « scoped » a été promue silencieusement à la racine via le transient : partagée par toutes les requêtes, jamais libérée avant l'arrêt.");
        });
    }

    public static ScenarioOutcome ScopedFromRoot(Contender contender)
    {
        var registrations = new Registrations().Scoped<DbSession>();
        return Guard(contender, registrations, container =>
        {
            var first = container.Root.GetService(typeof(DbSession));
            var second = container.Root.GetService(typeof(DbSession));
            return ReferenceEquals(first, second)
                ? new ScenarioOutcome(OutcomeKind.SilentBug, "La même instance « scoped » est renvoyée pour toujours : elle est devenue un singleton, jamais libérée avant l'arrêt.")
                : new ScenarioOutcome(OutcomeKind.Handled, "Une nouvelle instance a été renvoyée.");
        });
    }

    public static ScenarioOutcome TransientInSingleton(Contender contender)
    {
        var registrations = new Registrations().Singleton<PlainReporter>().Transient<PlainFormatter>();
        return Guard(contender, registrations, container =>
        {
            if (container.Owner is ServiceProvider nova)
            {
                var finding = nova.Diagnostics.Analyze().FirstOrDefault(f => f.Code == FindingCodes.TransientCapturedBySingleton);
                if (finding is not null)
                {
                    return new ScenarioOutcome(OutcomeKind.Reported, "Signalé par provider.Diagnostics.Analyze() (NOVA005) avant toute requête.", null, finding.Message);
                }
            }

            var first = (PlainReporter)container.Root.GetService(typeof(PlainReporter))!;
            var second = (PlainReporter)container.Root.GetService(typeof(PlainReporter))!;
            return ReferenceEquals(first.Formatter, second.Formatter)
                ? new ScenarioOutcome(OutcomeKind.SilentBug, "Le formatter « transient » est partagé par tous les appelants pendant toute la vie de l'application.")
                : new ScenarioOutcome(OutcomeKind.Handled, "Un nouveau formatter a été créé.");
        });
    }

    public static ScenarioOutcome Missing(Contender contender)
    {
        var registrations = new Registrations().Transient<OrderProcessor>().Singleton<Clock>();
        return Guard(contender, registrations, container =>
        {
            container.Root.GetService(typeof(Clock));
            container.Root.GetService(typeof(OrderProcessor));
            return new ScenarioOutcome(OutcomeKind.SilentBug, "Résolu sans erreur.");
        });
    }

    public static ScenarioOutcome MultipleErrors(Contender contender)
    {
        var registrations = new Registrations()
            .Transient<OrderProcessor>()
            .Transient<CycleA>()
            .Transient<CycleB>()
            .Scoped<DbSession>()
            .Singleton<ProductCache>();
        try
        {
            using var container = Disposable(contender.Build(registrations));
            var errors = 0;
            string? first = null;
            foreach (var type in new[] { typeof(OrderProcessor), typeof(CycleA), typeof(ProductCache) })
            {
                try
                {
                    var (provider, scope) = container.Value.CreateScope();
                    using (scope)
                    {
                        provider.GetService(type);
                    }
                }
                catch (InvalidOperationException exception)
                {
                    errors++;
                    first ??= exception.Message;
                    break;
                }
            }

            return new ScenarioOutcome(OutcomeKind.DetectedAtResolution, "Les erreurs apparaissent une par une, chacune à la première requête qui touche le service cassé.", null, first, errors);
        }
        catch (AggregateException exception)
        {
            return new ScenarioOutcome(OutcomeKind.DetectedAtBuild, $"Les {exception.InnerExceptions.Count} erreurs signalées ensemble au démarrage.", exception.GetType().Name, string.Join(Environment.NewLine, exception.InnerExceptions.Select(e => e.Message)), exception.InnerExceptions.Count);
        }
    }

    public static ScenarioOutcome Ambiguous(Contender contender)
    {
        var registrations = new Registrations().Singleton<Clock>().Singleton<DbSession>().Transient<TwoWays>();
        return Guard(contender, registrations, container =>
        {
            var instance = (TwoWays)container.Root.GetService(typeof(TwoWays))!;
            return new ScenarioOutcome(OutcomeKind.SilentBug, $"A choisi silencieusement le constructeur qui prend {instance.Chosen}.");
        });
    }

    public static ScenarioOutcome ConstructorCycle(Contender contender)
    {
        var registrations = new Registrations().Transient<CycleA>().Transient<CycleB>();
        return Guard(contender, registrations, container =>
        {
            container.Root.GetService(typeof(CycleA));
            return new ScenarioOutcome(OutcomeKind.SilentBug, "Résolu sans erreur.");
        });
    }

    public static ScenarioOutcome FactoryCycle(Contender contender)
    {
        var registrations = new Registrations()
            .Factory(typeof(FactoryA), Lifetime.Transient, sp => new FactoryA((FactoryB)sp.GetService(typeof(FactoryB))!))
            .Factory(typeof(FactoryB), Lifetime.Transient, sp => new FactoryB((FactoryA)sp.GetService(typeof(FactoryA))!));
        return Guard(contender, registrations, container =>
        {
            container.Root.GetService(typeof(FactoryA));
            return new ScenarioOutcome(OutcomeKind.SilentBug, "Résolu sans erreur.");
        });
    }

    public static ScenarioOutcome RootDisposableLeak(Contender contender)
    {
        const int Resolutions = 20_000;
        var registrations = new Registrations().Transient<TrackedResource>();
        return Guard(contender, registrations, container =>
        {
            var references = new List<WeakReference>(Resolutions);
            for (var i = 0; i < Resolutions; i++)
            {
                references.Add(Resolve(container));
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var alive = references.Count(r => r.IsAlive);
            if (container.Owner is ServiceProvider nova && nova.Diagnostics.RootDisposableTransientTypes.Count > 0)
            {
                return new ScenarioOutcome(OutcomeKind.Reported, $"{alive:N0} instances gardées en vie, mais la fuite est exposée par Diagnostics (NOVA009) et l'EventSource « Nova-DI ». ServiceProviderOptions.Strict en fait une erreur.", null, null, alive);
            }

            return alive > Resolutions / 2
                ? new ScenarioOutcome(OutcomeKind.SilentBug, $"{alive:N0} instances gardées en vie jusqu'à l'arrêt, sans aucun avertissement.", null, null, alive)
                : new ScenarioOutcome(OutcomeKind.Handled, "Les instances ont été collectées.", null, null, alive);
        });

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Resolve(BuiltContainer container) => new(container.Root.GetService(typeof(TrackedResource)));
    }

    public static ScenarioOutcome AsyncDispose(Contender contender)
    {
        var registrations = new Registrations().Scoped<TrackedResource>().Scoped<AsyncOnlyResource>();
        return Guard(contender, registrations, container =>
        {
            var (provider, scope) = container.CreateScope();
            var resource = (TrackedResource)provider.GetService(typeof(TrackedResource))!;
            provider.GetService(typeof(AsyncOnlyResource));
            try
            {
                scope.Dispose();
                return new ScenarioOutcome(OutcomeKind.Handled, "Libéré sans erreur.");
            }
            catch (InvalidOperationException exception)
            {
                return resource.IsDisposed
                    ? new ScenarioOutcome(OutcomeKind.Handled, "Erreur explicite, et toutes les autres ressources ont quand même été libérées.", exception.GetType().Name, exception.Message)
                    : new ScenarioOutcome(OutcomeKind.SilentBug, "La libération s'est arrêtée à la première erreur : l'autre IDisposable n'a jamais été libéré.", exception.GetType().Name, exception.Message);
            }
        });
    }

    public static ScenarioOutcome Decorator(Contender contender)
    {
        var registrations = new Registrations().Transient<IGreeter, Greeter>().Decorate(typeof(IGreeter), typeof(LoudGreeter));
        try
        {
            using var container = Disposable(contender.Build(registrations));
            var greeting = ((IGreeter)container.Value.Root.GetService(typeof(IGreeter))!).Greet();
            return new ScenarioOutcome(OutcomeKind.Handled, $"services.Decorate<IGreeter, LoudGreeter>() -> \"{greeting}\", validé et compilé comme n'importe quel service.");
        }
        catch (NotSupportedException exception)
        {
            return new ScenarioOutcome(OutcomeKind.NotSupported, "Pas d'API de décoration : il faut une bibliothèque tierce ou des fabriques écrites à la main.", null, exception.Message);
        }
    }

    private static ScenarioOutcome Guard(Contender contender, Registrations registrations, Func<BuiltContainer, ScenarioOutcome> body)
    {
        BuiltContainer container;
        try
        {
            container = contender.Build(registrations);
        }
        catch (AggregateException exception)
        {
            var inner = exception.InnerExceptions[0];
            return new ScenarioOutcome(OutcomeKind.DetectedAtBuild, "Refusé au démarrage, avant toute requête.", inner.GetType().Name, inner.Message);
        }
        catch (InvalidOperationException exception)
        {
            return new ScenarioOutcome(OutcomeKind.DetectedAtBuild, "Refusé au démarrage, avant toute requête.", exception.GetType().Name, exception.Message);
        }

        using (container.Owner)
        {
            try
            {
                return body(container);
            }
            catch (Exception exception) when (exception is InvalidOperationException or InsufficientExecutionStackException)
            {
                return new ScenarioOutcome(OutcomeKind.DetectedAtResolution, "Exception levée à la première résolution du service.", exception.GetType().Name, exception.Message);
            }
        }
    }

    private static DisposableBox Disposable(BuiltContainer container) => new(container);

    private sealed class DisposableBox(BuiltContainer value) : IDisposable
    {
        public BuiltContainer Value { get; } = value;

        public void Dispose() => Value.Owner.Dispose();
    }
}
