namespace Nova.DI.Comparison.Safety;

public sealed class DbSession : IDisposable
{
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}

public sealed class ProductCache(DbSession session)
{
    public DbSession Session { get; } = session;
}

public sealed class Formatter(DbSession session)
{
    public DbSession Session { get; } = session;
}

public sealed class Reporter(Formatter formatter)
{
    public Formatter Formatter { get; } = formatter;
}

public sealed class PlainFormatter
{
}

public sealed class PlainReporter(PlainFormatter formatter)
{
    public PlainFormatter Formatter { get; } = formatter;
}

public interface IMissingRepository
{
}

public sealed class Clock
{
}

public sealed class OrderProcessor(IMissingRepository repository, Clock clock)
{
    public IMissingRepository Repository { get; } = repository;

    public Clock Clock { get; } = clock;
}

public sealed class CycleA(CycleB b)
{
    public CycleB B { get; } = b;
}

public sealed class CycleB(CycleA a)
{
    public CycleA A { get; } = a;
}

public sealed class FactoryA(FactoryB b)
{
    public FactoryB B { get; } = b;
}

public sealed class FactoryB(FactoryA a)
{
    public FactoryA A { get; } = a;
}

public sealed class TwoWays
{
    public TwoWays(Clock clock)
    {
        Chosen = nameof(Clock);
    }

    public TwoWays(DbSession session)
    {
        Chosen = nameof(DbSession);
    }

    public string Chosen { get; }
}

public sealed class TrackedResource : IDisposable
{
    private readonly byte[] _payload = new byte[256];

    public bool IsDisposed { get; private set; }

    public int Size => _payload.Length;

    public void Dispose() => IsDisposed = true;
}

public sealed class AsyncOnlyResource : IAsyncDisposable
{
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public interface IGreeter
{
    string Greet();
}

public sealed class Greeter : IGreeter
{
    public string Greet() => "hello";
}

public sealed class LoudGreeter(IGreeter inner) : IGreeter
{
    public string Greet() => inner.Greet().ToUpperInvariant() + "!";
}
