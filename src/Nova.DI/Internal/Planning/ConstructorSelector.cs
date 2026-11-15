using System.Reflection;

namespace Nova.DI.Internal;

internal sealed class ConstructorSelector
{
    private readonly Func<ParameterInfo, object?, bool> _canResolve;

    public ConstructorSelector(Func<ParameterInfo, object?, bool> canResolve)
    {
        _canResolve = canResolve;
    }

    public ConstructorSelector(Func<Type, bool> isService)
        : this((parameter, _) => isService(parameter.ParameterType))
    {
    }

    public ConstructorInfo Select(Type implementation, object? serviceKey = null, Type? decoratedType = null)
    {
        var constructors = implementation.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
        if (constructors.Length == 0)
        {
            throw ResolutionException.NoPublicConstructor(implementation);
        }

        if (constructors.Length == 1)
        {
            return constructors[0];
        }

        ConstructorInfo? marked = null;
        foreach (var constructor in constructors)
        {
            if (constructor.IsDefined(typeof(InjectionConstructorAttribute), false))
            {
                if (marked is not null)
                {
                    throw ResolutionException.MultipleInjectionConstructors(implementation);
                }

                marked = constructor;
            }
        }

        if (marked is not null)
        {
            return marked;
        }

        var candidates = constructors
            .Select(c => (Constructor: c, Parameters: c.GetParameters()))
            .OrderByDescending(c => c.Parameters.Length)
            .ToArray();

        ConstructorInfo? best = null;
        HashSet<Type>? bestParameters = null;
        List<ConstructorInfo>? ambiguous = null;
        foreach (var (constructor, parameters) in candidates)
        {
            if (!IsSatisfiable(parameters, serviceKey, decoratedType))
            {
                continue;
            }

            if (best is null)
            {
                best = constructor;
                bestParameters = [.. parameters.Select(p => p.ParameterType)];
                continue;
            }

            foreach (var parameter in parameters)
            {
                if (!bestParameters!.Contains(parameter.ParameterType))
                {
                    ambiguous ??= [best];
                    ambiguous.Add(constructor);
                    break;
                }
            }
        }

        if (best is null)
        {
            throw ResolutionException.NoSatisfiableConstructor(implementation);
        }

        if (ambiguous is not null)
        {
            throw ResolutionException.AmbiguousConstructors(implementation, ambiguous.Select(Describe));
        }

        return best;
    }

    private bool IsSatisfiable(ParameterInfo[] parameters, object? serviceKey, Type? decoratedType)
    {
        foreach (var parameter in parameters)
        {
            if (decoratedType is not null && parameter.ParameterType == decoratedType)
            {
                continue;
            }

            if (!_canResolve(parameter, serviceKey) && !parameter.HasDefaultValue)
            {
                return false;
            }
        }

        return true;
    }

    private static string Describe(ConstructorInfo constructor)
        => "(" + string.Join(", ", constructor.GetParameters().Select(p => TypeNames.Of(p.ParameterType))) + ")";
}
