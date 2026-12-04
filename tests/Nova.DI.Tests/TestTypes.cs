namespace Nova.DI.Tests;

public interface IFoo
{
}

public interface IBar
{
}

public interface IBaz
{
}

public sealed class FooA : IFoo
{
}

public sealed class FooB : IFoo
{
}

public sealed class Bar : IBar
{
}

public sealed class BarWithFoo : IBar
{
    public BarWithFoo(IFoo foo) => Foo = foo;

    public IFoo Foo { get; }
}

public sealed class Baz : IBaz
{
    public Baz(IFoo foo, IBar bar)
    {
        Foo = foo;
        Bar = bar;
    }

    public IFoo Foo { get; }

    public IBar Bar { get; }
}

public sealed class Counter
{
    private int _value;

    public int Value => Volatile.Read(ref _value);

    public int Increment() => Interlocked.Increment(ref _value);
}

public sealed class DisposalLog
{
    private readonly List<string> _entries = [];

    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public void Add(string entry)
    {
        lock (_entries)
        {
            _entries.Add(entry);
        }
    }
}

public sealed class Disposable : IDisposable
{
    public bool IsDisposed { get; private set; }

    public int DisposeCount { get; private set; }

    public void Dispose()
    {
        IsDisposed = true;
        DisposeCount++;
    }
}

public sealed class AsyncOnlyDisposable : IAsyncDisposable
{
    public bool IsDisposed { get; private set; }

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}

public sealed class DualDisposable : IDisposable, IAsyncDisposable
{
    public bool SyncDisposed { get; private set; }

    public bool AsyncDisposed { get; private set; }

    public void Dispose() => SyncDisposed = true;

    public ValueTask DisposeAsync()
    {
        AsyncDisposed = true;
        return ValueTask.CompletedTask;
    }
}

public sealed class LoggedFirst : IDisposable
{
    private readonly DisposalLog _log;

    public LoggedFirst(DisposalLog log) => _log = log;

    public void Dispose() => _log.Add("First");
}

public sealed class LoggedSecond : IDisposable
{
    private readonly DisposalLog _log;

    public LoggedSecond(DisposalLog log, LoggedFirst first)
    {
        _log = log;
        First = first;
    }

    public LoggedFirst First { get; }

    public void Dispose() => _log.Add("Second");
}

public sealed class ThrowingDisposable : IDisposable
{
    public void Dispose() => throw new InvalidOperationException("boom");
}

public sealed class CycleA
{
    public CycleA(CycleB b) => B = b;

    public CycleB B { get; }
}

public sealed class CycleB
{
    public CycleB(CycleA a) => A = a;

    public CycleA A { get; }
}

public sealed class SelfCycle
{
    public SelfCycle(SelfCycle self) => Self = self;

    public SelfCycle Self { get; }
}

public sealed class CycleX
{
    public CycleX(CycleY y) => Y = y;

    public CycleY Y { get; }
}

public sealed class CycleY
{
    public CycleY(CycleZ z) => Z = z;

    public CycleZ Z { get; }
}

public sealed class CycleZ
{
    public CycleZ(CycleX x) => X = x;

    public CycleX X { get; }
}

public sealed class ScopedDependency
{
}

public sealed class SingletonConsumer
{
    public SingletonConsumer(ScopedDependency dependency) => Dependency = dependency;

    public ScopedDependency Dependency { get; }
}

public sealed class TransientMiddle
{
    public TransientMiddle(ScopedDependency dependency) => Dependency = dependency;

    public ScopedDependency Dependency { get; }
}

public sealed class IndirectSingletonConsumer
{
    public IndirectSingletonConsumer(TransientMiddle middle) => Middle = middle;

    public TransientMiddle Middle { get; }
}

public sealed class SecondParameterCaptive
{
    public SecondParameterCaptive(IFoo foo, ScopedDependency dependency)
    {
        Foo = foo;
        Dependency = dependency;
    }

    public IFoo Foo { get; }

    public ScopedDependency Dependency { get; }
}

public interface IRepository<T>
{
    Type EntityType { get; }
}

public sealed class Repository<T> : IRepository<T>
{
    public Type EntityType => typeof(T);
}

public sealed class SpecialOrderRepository : IRepository<Order>
{
    public Type EntityType => typeof(Order);
}

public interface IEntity
{
}

public sealed class Order : IEntity
{
}

public sealed class Customer : IEntity
{
}

public sealed class ConstrainedRepository<T> : IRepository<T>
    where T : IEntity
{
    public Type EntityType => typeof(T);
}

public abstract class RepositoryBase<T>
{
}

public sealed class DerivedRepository<T> : RepositoryBase<T>
{
}

public interface IPair<TFirst, TSecond>
{
}

public sealed class Pair<TFirst, TSecond> : IPair<TFirst, TSecond>
{
}

public sealed class SingleArgumentGeneric<T> : IRepository<T>
{
    public Type EntityType => typeof(T);
}

public abstract class AbstractFoo : IFoo
{
}

public sealed class NoPublicConstructor
{
    private NoPublicConstructor()
    {
    }

    public static NoPublicConstructor Create() => new();
}

public sealed class MultipleConstructors
{
    public MultipleConstructors()
    {
        Used = "empty";
    }

    public MultipleConstructors(IFoo foo)
    {
        Used = "foo";
        Foo = foo;
    }

    public MultipleConstructors(IFoo foo, IBar bar)
    {
        Used = "foo+bar";
        Foo = foo;
        Bar = bar;
    }

    public string Used { get; }

    public IFoo? Foo { get; }

    public IBar? Bar { get; }
}

public sealed class AmbiguousConstructors
{
    public AmbiguousConstructors(IFoo foo)
    {
        Foo = foo;
    }

    public AmbiguousConstructors(IBar bar)
    {
        Bar = bar;
    }

    public IFoo? Foo { get; }

    public IBar? Bar { get; }
}

public sealed class MarkedConstructor
{
    public MarkedConstructor(IFoo foo, IBar bar)
    {
        Used = "long";
    }

    [InjectionConstructor]
    public MarkedConstructor(IFoo foo)
    {
        Used = "marked";
    }

    public string Used { get; }
}

public sealed class DoublyMarkedConstructor
{
    [InjectionConstructor]
    public DoublyMarkedConstructor(IFoo foo)
    {
    }

    [InjectionConstructor]
    public DoublyMarkedConstructor(IBar bar)
    {
    }
}

public enum Color
{
    Red = 1,
    Green = 2,
}

public sealed class OptionalParameters
{
    public OptionalParameters(
        int number = 5,
        CancellationToken token = default,
        int? nullableNumber = null,
        string? text = null,
        Color color = Color.Green,
        IBar? bar = null)
    {
        Number = number;
        Token = token;
        NullableNumber = nullableNumber;
        Text = text;
        Color = color;
        Bar = bar;
    }

    public int Number { get; }

    public CancellationToken Token { get; }

    public int? NullableNumber { get; }

    public string? Text { get; }

    public Color Color { get; }

    public IBar? Bar { get; }
}

public sealed class NeedsProvider
{
    public NeedsProvider(IServiceProvider provider, IServiceScopeFactory scopeFactory)
    {
        Provider = provider;
        ScopeFactory = scopeFactory;
    }

    public IServiceProvider Provider { get; }

    public IServiceScopeFactory ScopeFactory { get; }
}

public sealed class NeedsFooTwice
{
    public NeedsFooTwice(IFoo first, IFoo second)
    {
        First = first;
        Second = second;
    }

    public IFoo First { get; }

    public IFoo Second { get; }
}

public sealed class NeedsAllFoos
{
    public NeedsAllFoos(IEnumerable<IFoo> foos) => Foos = [.. foos];

    public IReadOnlyList<IFoo> Foos { get; }
}

public sealed class FailsOnce
{
    public FailsOnce(Counter counter)
    {
        if (counter.Increment() == 1)
        {
            throw new InvalidOperationException("first attempt fails");
        }
    }
}

public sealed class Marker
{
}
