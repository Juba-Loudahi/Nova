using Nova.DI.Comparison.Domain;
using Ms = Microsoft.Extensions.DependencyInjection;

namespace Nova.DI.Comparison;

public enum OperationKind
{
    ResolveFromRoot,
    ResolveKeyedFromRoot,
    ResolveInLongLivedScope,
    ScopePerOperation,
}

public sealed class PerformanceScenario
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public required Registrations Registrations { get; init; }

    public required Type ServiceType { get; init; }

    public object? ServiceKey { get; init; }

    public OperationKind Operation { get; init; } = OperationKind.ResolveFromRoot;

    public Func<object?>? Manual { get; init; }

    public int Nodes { get; init; }

    public Func<object?> CreateOperation(BuiltContainer container, out IDisposable? state)
    {
        state = null;
        var type = ServiceType;
        switch (Operation)
        {
            case OperationKind.ResolveFromRoot:
            {
                var root = container.Root;
                return () => root.GetService(type);
            }

            case OperationKind.ResolveKeyedFromRoot:
            {
                var key = ServiceKey!;
                if (container.Root is IKeyedServiceProvider nova)
                {
                    return () => nova.GetKeyedService(type, key);
                }

                var microsoft = (Ms.IKeyedServiceProvider)container.Root;
                return () => microsoft.GetKeyedService(type, key);
            }

            case OperationKind.ResolveInLongLivedScope:
            {
                var (provider, scope) = container.CreateScope();
                state = scope;
                return () => provider.GetService(type);
            }

            default:
            {
                var create = container.CreateScope;
                return () =>
                {
                    var (provider, scope) = create();
                    var result = provider.GetService(type);
                    scope.Dispose();
                    return result;
                };
            }
        }
    }
}

public static class PerformanceCatalog
{
    private static readonly SystemClock Clock = new();
    private static readonly ConsoleSink Sink = new();
    private static readonly SqlOrderRepository CachedRepository = new(new AppDbContext());
    private static readonly IOrderValidator[] Validators = [new StockValidator(), new PriceValidator()];

    public static IReadOnlyList<PerformanceScenario> All { get; } =
    [
        new()
        {
            Id = "transient-graph",
            Title = "Graphe transient",
            Description = "ICheckout -> Checkout(IPriceCalculator, IClock) : deux transients et un singleton, résolus depuis la racine.",
            ServiceType = typeof(ICheckout),
            Nodes = 3,
            Registrations = new Registrations()
                .Transient<ICheckout, Checkout>()
                .Transient<IPriceCalculator, PriceCalculator>()
                .Singleton<IClock, SystemClock>(),
            Manual = static () => new Checkout(new PriceCalculator(), Clock),
        },
        new()
        {
            Id = "singleton",
            Title = "Singleton",
            Description = "Un singleton déjà créé : le coût pur de la recherche.",
            ServiceType = typeof(IClock),
            Nodes = 1,
            Registrations = new Registrations().Singleton<IClock, SystemClock>(),
            Manual = static () => Clock,
        },
        new()
        {
            Id = "scoped-request",
            Title = "Scope de requête",
            Description = "Créer un scope, résoudre un OrderService (2 repositories scoped partageant un DbContext jetable, une horloge singleton, 2 validateurs singleton), détruire le scope.",
            ServiceType = typeof(IOrderService),
            Operation = OperationKind.ScopePerOperation,
            Nodes = 7,
            Registrations = RequestGraph(),
            Manual = static () =>
            {
                var db = new AppDbContext();
                var service = new OrderService(new SqlOrderRepository(db), new SqlCustomerRepository(db), Clock, new IOrderValidator[] { Validators[0], Validators[1] });
                db.Dispose();
                return service;
            },
        },
        new()
        {
            Id = "scoped-reuse",
            Title = "Scoped (en cache)",
            Description = "Résoudre un repository scoped déjà présent dans un scope de longue durée.",
            ServiceType = typeof(IOrderRepository),
            Operation = OperationKind.ResolveInLongLivedScope,
            Nodes = 2,
            Registrations = RequestGraph(),
            Manual = static () => CachedRepository,
        },
        new()
        {
            Id = "collection",
            Title = "IEnumerable de 5",
            Description = "IEnumerable<IRule> avec cinq implémentations transient.",
            ServiceType = typeof(IEnumerable<IRule>),
            Nodes = 6,
            Registrations = new Registrations()
                .Transient<IRule, Rule1>()
                .Transient<IRule, Rule2>()
                .Transient<IRule, Rule3>()
                .Transient<IRule, Rule4>()
                .Transient<IRule, Rule5>(),
            Manual = static () => new IRule[] { new Rule1(), new Rule2(), new Rule3(), new Rule4(), new Rule5() },
        },
        new()
        {
            Id = "open-generic",
            Title = "Générique ouvert",
            Description = "IRepository<Order> fermé à partir de l'enregistrement ouvert IRepository<> -> Repository<>.",
            ServiceType = typeof(IRepository<Order>),
            Nodes = 2,
            Registrations = new Registrations()
                .Add(typeof(IRepository<>), typeof(Repository<>), Lifetime.Transient)
                .Singleton<IClock, SystemClock>(),
            Manual = static () => new Repository<Order>(Clock),
        },
        new()
        {
            Id = "deep-graph",
            Title = "Graphe profond",
            Description = "Dix niveaux transient imbriqués, chacun dépendant aussi d'un singleton ou d'une feuille transient (21 nœuds).",
            ServiceType = typeof(Level0),
            Nodes = 21,
            Registrations = new Registrations()
                .Transient<Level0>().Transient<Level1>().Transient<Level2>().Transient<Level3>().Transient<Level4>()
                .Transient<Level5>().Transient<Level6>().Transient<Level7>().Transient<Level8>().Transient<Level9>()
                .Singleton<IClock, SystemClock>()
                .Singleton<ILogSink, ConsoleSink>()
                .Transient<IPriceCalculator, PriceCalculator>(),
            Manual = static () => new Level0(new Level1(new Level2(new Level3(new Level4(new Level5(new Level6(new Level7(new Level8(new Level9(Clock), Sink), new PriceCalculator()), Clock), Sink), new PriceCalculator()), Clock), Sink), new PriceCalculator()), Clock),
        },
        new()
        {
            Id = "keyed",
            Title = "Service à clé",
            Description = "GetKeyedService(IPaymentGateway, \"stripe\") parmi deux transients à clé.",
            ServiceType = typeof(IPaymentGateway),
            ServiceKey = "stripe",
            Operation = OperationKind.ResolveKeyedFromRoot,
            Nodes = 1,
            Registrations = new Registrations()
                .Keyed(typeof(IPaymentGateway), "stripe", typeof(StripeGateway), Lifetime.Transient)
                .Keyed(typeof(IPaymentGateway), "paypal", typeof(PaypalGateway), Lifetime.Transient),
            Manual = static () => new StripeGateway(),
        },
        new()
        {
            Id = "factory",
            Title = "Fabrique",
            Description = "Un transient enregistré avec une fabrique lambda qui résout un singleton.",
            ServiceType = typeof(ICheckout),
            Nodes = 3,
            Registrations = new Registrations()
                .Factory(typeof(ICheckout), Lifetime.Transient, static sp => new Checkout(new PriceCalculator(), (IClock)sp.GetService(typeof(IClock))!))
                .Singleton<IClock, SystemClock>(),
            Manual = static () => new Checkout(new PriceCalculator(), Clock),
        },
    ];

    public static Registrations ColdStart(int registrations)
    {
        var result = new Registrations()
            .Singleton<IClock, SystemClock>()
            .Singleton<ILogSink, ConsoleSink>()
            .Transient<IPriceCalculator, PriceCalculator>();
        Type[] implementations = [typeof(Cold0), typeof(Cold1), typeof(Cold2), typeof(Cold3), typeof(Cold4)];
        for (var i = 0; i < registrations; i++)
        {
            result.Add(typeof(IColdService), implementations[i % implementations.Length], i % 3 == 0 ? Lifetime.Singleton : Lifetime.Transient);
        }

        return result;
    }

    private static Registrations RequestGraph() => new Registrations()
        .Transient<IOrderService, OrderService>()
        .Scoped<IOrderRepository, SqlOrderRepository>()
        .Scoped<ICustomerRepository, SqlCustomerRepository>()
        .Scoped<AppDbContext>()
        .Singleton<IClock, SystemClock>()
        .Singleton<IOrderValidator, StockValidator>()
        .Singleton<IOrderValidator, PriceValidator>();
}
