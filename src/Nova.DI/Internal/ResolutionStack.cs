namespace Nova.DI.Internal;

internal sealed class ResolutionStack
{
    [ThreadStatic]
    private static ResolutionStack? _current;

    private Frame[] _frames = new Frame[16];
    private int _count;

    public static ResolutionStack Current => _current ??= new ResolutionStack();

    public bool Contains(ServiceScope scope, in ServiceCacheKey key)
    {
        var frames = _frames;
        for (var i = _count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(frames[i].Scope, scope) && frames[i].Key.Equals(key))
            {
                return true;
            }
        }

        return false;
    }

    public void Push(ServiceScope scope, in ServiceCacheKey key)
    {
        if (_count == _frames.Length)
        {
            Array.Resize(ref _frames, _frames.Length * 2);
        }

        _frames[_count++] = new Frame(scope, key);
    }

    public void Pop() => _frames[--_count] = default;

    public List<Type> Cycle(ServiceScope scope, in ServiceCacheKey key)
    {
        var start = 0;
        for (var i = _count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_frames[i].Scope, scope) && _frames[i].Key.Equals(key))
            {
                start = i;
                break;
            }
        }

        var cycle = new List<Type>(_count - start + 1);
        for (var i = start; i < _count; i++)
        {
            cycle.Add(_frames[i].Key.Identifier.ServiceType);
        }

        cycle.Add(key.Identifier.ServiceType);
        return cycle;
    }

    private readonly record struct Frame(ServiceScope Scope, ServiceCacheKey Key);
}
