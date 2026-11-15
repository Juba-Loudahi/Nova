using System.Text;

namespace Nova.DI.Internal;

internal sealed class CallSiteChain
{
    private readonly List<(ServiceCacheKey Key, Type? Implementation)> _path = [];
    private readonly HashSet<ServiceCacheKey> _inProgress = [];

    public int Depth => _path.Count;

    public void Enter(ServiceCacheKey key, Type? implementationType)
    {
        if (!_inProgress.Add(key))
        {
            throw new CircularDependencyException(BuildCycle(key));
        }

        _path.Add((key, implementationType));
    }

    public void Exit(ServiceCacheKey key)
    {
        _inProgress.Remove(key);
        _path.RemoveAt(_path.Count - 1);
    }

    public string DescribePath()
    {
        if (_path.Count == 0)
        {
            return "(root)";
        }

        var builder = new StringBuilder();
        for (var i = 0; i < _path.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" -> ");
            }

            var (key, implementation) = _path[i];
            builder.Append(key.Identifier.ToString());
            if (implementation is not null && implementation != key.Identifier.ServiceType)
            {
                builder.Append('(').Append(TypeNames.Of(implementation)).Append(')');
            }
        }

        return builder.ToString();
    }

    private List<Type> BuildCycle(ServiceCacheKey repeated)
    {
        var start = _path.FindIndex(step => step.Key == repeated);
        var cycle = new List<Type>(_path.Count - start + 1);
        for (var i = start; i < _path.Count; i++)
        {
            cycle.Add(_path[i].Key.Identifier.ServiceType);
        }

        cycle.Add(repeated.Identifier.ServiceType);
        return cycle;
    }
}
