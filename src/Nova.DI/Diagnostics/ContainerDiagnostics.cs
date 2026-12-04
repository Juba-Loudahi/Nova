using System.Globalization;
using System.Text;
using Nova.DI.Internal;

namespace Nova.DI;

public sealed class ContainerDiagnostics
{
    private readonly ServiceProvider _provider;

    internal ContainerDiagnostics(ServiceProvider provider)
    {
        _provider = provider;
    }

    public IReadOnlyList<ServiceDescriptor> Registrations => _provider.CallSiteFactory.Descriptors;

    public IReadOnlyList<Type> RootDisposableTransientTypes => [.. _provider.RootDisposableTransientTypes];

    public ContainerStatistics GetStatistics()
    {
        var accessors = _provider.Accessors.Where(a => a.CallSite is not null).ToArray();
        return new ContainerStatistics(
            Registrations.Count,
            _provider.CallSiteFactory.CachedCallSiteCount,
            accessors.Length,
            accessors.Count(a => a.IsCompiled),
            _provider.ScopesCreated,
            _provider.ScopesDisposed,
            _provider.RootScope.CachedInstanceCount,
            _provider.RootScope.TrackedDisposableCount,
            _provider.RootDisposableTransientCount,
            _provider.Options.Mode,
            _provider.BuildDuration);
    }

    public DependencyNode DescribeDependencyTree(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        var callSite = _provider.CallSiteFactory.GetCallSite(new ServiceIdentifier(serviceType, serviceKey), new CallSiteChain())
            ?? throw ResolutionException.NotRegistered(serviceType, serviceKey);
        return DependencyTreeBuilder.Instance.Build(callSite);
    }

    public IReadOnlyList<DiagnosticFinding> Analyze(bool includeFrameworkServices = false)
    {
        var findings = new List<DiagnosticFinding>();
        var validator = _provider.Validator ?? new CallSiteValidator();
        var descriptors = _provider.CallSiteFactory.Descriptors;
        var planned = new List<ServiceCallSite>();
        for (var i = 0; i < descriptors.Count; i++)
        {
            var descriptor = descriptors[i];
            var service = Describe(descriptor);
            try
            {
                var callSite = _provider.CallSiteFactory.GetCallSite(i, new CallSiteChain());
                if (callSite is not null)
                {
                    validator.Validate(callSite);
                    planned.Add(callSite);
                }
            }
            catch (CircularDependencyException exception)
            {
                findings.Add(new DiagnosticFinding(FindingSeverity.Error, FindingCodes.CircularDependency, service, exception.Message));
            }
            catch (CaptiveDependencyException exception)
            {
                findings.Add(new DiagnosticFinding(FindingSeverity.Error, FindingCodes.CaptiveDependency, service, exception.Message));
            }
            catch (ResolutionException exception)
            {
                var code = exception.Message.Contains("constructor", StringComparison.OrdinalIgnoreCase)
                    && !exception.Message.StartsWith("Unable to resolve", StringComparison.Ordinal)
                    ? FindingCodes.ConstructorSelection
                    : FindingCodes.MissingDependency;
                findings.Add(new DiagnosticFinding(FindingSeverity.Error, code, service, exception.Message));
            }

            if (includeFrameworkServices || !IsFramework(descriptor.ServiceType))
            {
                AnalyzeDescriptor(descriptor, service, findings);
            }
        }

        foreach (var group in descriptors
            .Where(d => !d.IsDecorator && (includeFrameworkServices || !IsFramework(d.ServiceType)))
            .GroupBy(d => (d.ServiceType, d.ServiceKey))
            .Where(g => g.Count() > 1))
        {
            var winner = group.Last();
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Info,
                FindingCodes.ShadowedRegistration,
                Describe(winner),
                $"{group.Count()} registrations exist for '{TypeNames.Of(group.Key.ServiceType)}'. Single resolutions use the last one ({winner}); the others are only reachable through IEnumerable<{TypeNames.Of(group.Key.ServiceType)}>."));
        }

        var reported = new HashSet<(Type, Type)>();
        foreach (var callSite in planned)
        {
            FindTransientsInSingletons(callSite, null, findings, reported, 0, includeFrameworkServices);
        }

        foreach (var type in _provider.RootDisposableTransientTypes)
        {
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Warning,
                FindingCodes.RootDisposableTransient,
                TypeNames.Of(type),
                ScopeValidationException.DisposableTransientFromRoot(type).Message));
        }

        return [.. findings.OrderByDescending(f => f.Severity).ThenBy(f => f.Code, StringComparer.Ordinal).ThenBy(f => f.Service, StringComparer.Ordinal)];
    }

    public string ExportGraphviz()
    {
        var graph = CollectGraph();
        var builder = new StringBuilder();
        builder.AppendLine("digraph Container {");
        builder.AppendLine("  rankdir=LR;");
        builder.AppendLine("  node [shape=box, style=\"rounded,filled\", fontname=\"Segoe UI\"];");
        foreach (var node in graph.Nodes)
        {
            builder.Append(CultureInfo.InvariantCulture, $"  {node.Id} [label=\"{Escape(node.Label)}\", fillcolor=\"{ColorOf(node.Lifetime)}\"];").AppendLine();
        }

        foreach (var (from, to) in graph.Edges)
        {
            builder.Append(CultureInfo.InvariantCulture, $"  {from} -> {to};").AppendLine();
        }

        builder.AppendLine("}");
        return builder.ToString();
    }

    public string ExportMermaid()
    {
        var graph = CollectGraph();
        var builder = new StringBuilder();
        builder.AppendLine("graph LR");
        foreach (var node in graph.Nodes)
        {
            builder.Append(CultureInfo.InvariantCulture, $"  {node.Id}[\"{MermaidLabel(node.Label)}\"]:::{node.Lifetime.ToLowerInvariant().Replace("-", string.Empty, StringComparison.Ordinal)}").AppendLine();
        }

        foreach (var (from, to) in graph.Edges)
        {
            builder.Append(CultureInfo.InvariantCulture, $"  {from} --> {to}").AppendLine();
        }

        builder.AppendLine("  classDef singleton fill:#dbeafe,stroke:#2563eb,color:#1e3a8a");
        builder.AppendLine("  classDef scoped fill:#ede9fe,stroke:#7c3aed,color:#4c1d95");
        builder.AppendLine("  classDef transient fill:#ffedd5,stroke:#ea580c,color:#7c2d12");
        builder.AppendLine("  classDef instance fill:#dcfce7,stroke:#16a34a,color:#14532d");
        builder.AppendLine("  classDef collection fill:#f1f5f9,stroke:#64748b,color:#0f172a");
        builder.AppendLine("  classDef builtin fill:#f1f5f9,stroke:#94a3b8,color:#334155");
        return builder.ToString();
    }

    private static void AnalyzeDescriptor(ServiceDescriptor descriptor, string service, List<DiagnosticFinding> findings)
    {
        if (descriptor.IsDecorator)
        {
            return;
        }

        var implementation = descriptor.ImplementationType;
        if (implementation is not null && descriptor.Lifetime == ServiceLifetime.Transient && ResultCache.IsDisposable(implementation))
        {
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Info,
                FindingCodes.DisposableTransient,
                service,
                $"'{TypeNames.Of(implementation)}' is a disposable transient: every instance is tracked until its scope ends. Never resolve it from the root provider."));
        }

        if (implementation is not null && typeof(IAsyncDisposable).IsAssignableFrom(implementation) && !typeof(IDisposable).IsAssignableFrom(implementation))
        {
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Warning,
                FindingCodes.AsyncOnlyDisposable,
                service,
                $"'{TypeNames.Of(implementation)}' only implements IAsyncDisposable: scopes owning it must be disposed with DisposeAsync()."));
        }

        if (descriptor.HasFactory && descriptor.Lifetime == ServiceLifetime.Singleton)
        {
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Info,
                FindingCodes.FactoryRegistration,
                service,
                "Singleton registered with a factory: its dependencies are invisible to static validation and only checked when it is first resolved."));
        }
    }

    private static void FindTransientsInSingletons(ServiceCallSite callSite, ServiceCallSite? singleton, List<DiagnosticFinding> findings, HashSet<(Type, Type)> reported, int depth, bool includeFramework)
    {
        if (depth > 64)
        {
            return;
        }

        if (callSite.Cache.Location == CacheLocation.Root)
        {
            singleton = callSite;
        }
        else if (singleton is not null
            && callSite.Kind is CallSiteKind.Constructor or CallSiteKind.Factory
            && callSite.Cache.Location is CacheLocation.None or CacheLocation.Dispose
            && (includeFramework || !IsFramework(singleton.ServiceType))
            && reported.Add((singleton.ServiceType, callSite.ServiceType)))
        {
            findings.Add(new DiagnosticFinding(
                FindingSeverity.Warning,
                FindingCodes.TransientCapturedBySingleton,
                TypeNames.Of(singleton.ServiceType),
                $"The singleton '{TypeNames.Of(singleton.ServiceType)}' captures the transient '{TypeNames.Of(callSite.ServiceType)}', which therefore lives as long as the application. Make sure it is thread-safe, or register it as a singleton explicitly."));
        }

        var children = callSite switch
        {
            ConstructorCallSite constructor => constructor.ParameterCallSites,
            EnumerableCallSite enumerable => enumerable.Items,
            _ => [],
        };
        foreach (var child in children)
        {
            FindTransientsInSingletons(child, singleton, findings, reported, depth + 1, includeFramework);
        }
    }

    private Graph CollectGraph()
    {
        var graph = new Graph();
        var descriptors = _provider.CallSiteFactory.Descriptors;
        for (var i = 0; i < descriptors.Count; i++)
        {
            ServiceCallSite? callSite;
            try
            {
                callSite = _provider.CallSiteFactory.GetCallSite(i, new CallSiteChain());
            }
            catch (DependencyInjectionException)
            {
                continue;
            }

            if (callSite is not null)
            {
                graph.Visit(callSite, 0);
            }
        }

        return graph;
    }

    private static bool IsFramework(Type type)
    {
        var name = type.Namespace;
        return name is not null && (name.StartsWith("Microsoft.", StringComparison.Ordinal) || name.StartsWith("System.", StringComparison.Ordinal) || name == "System");
    }

    private static string Describe(ServiceDescriptor descriptor)
        => descriptor.ServiceKey is null ? TypeNames.Of(descriptor.ServiceType) : $"{TypeNames.Of(descriptor.ServiceType)}[{descriptor.ServiceKey}]";

    private static string Escape(string value) => value.Replace("\"", "'", StringComparison.Ordinal);

    private static string MermaidLabel(string value)
        => Escape(value)
            .Replace("<", "#lt;", StringComparison.Ordinal)
            .Replace(">", "#gt;", StringComparison.Ordinal)
            .Replace("\\n", "<br/>", StringComparison.Ordinal);

    private static string ColorOf(string lifetime) => lifetime switch
    {
        "Singleton" => "#dbeafe",
        "Scoped" => "#ede9fe",
        "Transient" => "#ffedd5",
        "Instance" => "#dcfce7",
        _ => "#f1f5f9",
    };

    private sealed class Graph
    {
        private readonly Dictionary<string, GraphNode> _nodes = new(StringComparer.Ordinal);
        private readonly HashSet<(string, string)> _edges = [];

        public IEnumerable<GraphNode> Nodes => _nodes.Values;

        public IEnumerable<(string From, string To)> Edges => _edges;

        public string Visit(ServiceCallSite callSite, int depth)
        {
            var implementation = callSite.ImplementationType is null ? null : TypeNames.Of(callSite.ImplementationType);
            var lifetime = DependencyTreeBuilder.LifetimeOf(callSite);
            var identity = $"{callSite.Cache.Key.Identifier}|{implementation}|{lifetime}";
            if (_nodes.TryGetValue(identity, out var existing))
            {
                return existing.Id;
            }

            var service = callSite.Cache.Key.Identifier.ServiceKey is null
                ? TypeNames.Of(callSite.ServiceType)
                : $"{TypeNames.Of(callSite.ServiceType)} [{callSite.Cache.Key.Identifier.ServiceKey}]";
            var label = implementation is null || implementation == service ? $"{service}\\n{lifetime}" : $"{service}\\n{implementation}\\n{lifetime}";
            var node = new GraphNode("n" + _nodes.Count.ToString(CultureInfo.InvariantCulture), label, lifetime);
            _nodes[identity] = node;
            if (depth > 64)
            {
                return node.Id;
            }

            var children = callSite switch
            {
                ConstructorCallSite constructor => constructor.ParameterCallSites,
                EnumerableCallSite enumerable => enumerable.Items,
                _ => [],
            };
            foreach (var child in children)
            {
                _edges.Add((node.Id, Visit(child, depth + 1)));
            }

            return node.Id;
        }
    }

    private sealed record GraphNode(string Id, string Label, string Lifetime);
}
