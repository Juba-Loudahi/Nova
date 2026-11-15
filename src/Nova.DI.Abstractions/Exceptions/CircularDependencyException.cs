using Nova.DI.Internal;

namespace Nova.DI;

public sealed class CircularDependencyException : DependencyInjectionException
{
    public CircularDependencyException(IReadOnlyList<Type> path)
        : base(BuildMessage(path))
    {
        Path = path;
    }

    public IReadOnlyList<Type> Path { get; }

    private static string BuildMessage(IReadOnlyList<Type> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var chain = string.Join(" -> ", path.Select(TypeNames.Of));
        return $"A circular dependency was detected: {chain}. No construction order exists for this graph. Extract the logic both services need into a third service that they both depend on.";
    }
}
