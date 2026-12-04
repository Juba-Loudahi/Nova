namespace Nova.DI.Comparison.Domain;

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}

public interface IPriceCalculator
{
    decimal Total(int quantity);
}

public sealed class PriceCalculator : IPriceCalculator
{
    public decimal Total(int quantity) => quantity * 9.99m;
}

public interface ICheckout
{
}

public sealed class Checkout : ICheckout
{
    public Checkout(IPriceCalculator calculator, IClock clock)
    {
        Calculator = calculator;
        Clock = clock;
    }

    public IPriceCalculator Calculator { get; }

    public IClock Clock { get; }
}

public sealed class AppDbContext : IDisposable
{
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}

public interface IOrderRepository
{
}

public sealed class SqlOrderRepository : IOrderRepository
{
    public SqlOrderRepository(AppDbContext db) => Db = db;

    public AppDbContext Db { get; }
}

public interface ICustomerRepository
{
}

public sealed class SqlCustomerRepository : ICustomerRepository
{
    public SqlCustomerRepository(AppDbContext db) => Db = db;

    public AppDbContext Db { get; }
}

public interface IOrderValidator
{
}

public sealed class StockValidator : IOrderValidator
{
}

public sealed class PriceValidator : IOrderValidator
{
}

public interface IOrderService
{
}

public sealed class OrderService : IOrderService
{
    public OrderService(IOrderRepository orders, ICustomerRepository customers, IClock clock, IEnumerable<IOrderValidator> validators)
    {
        Orders = orders;
        Customers = customers;
        Clock = clock;
        Validators = validators;
    }

    public IOrderRepository Orders { get; }

    public ICustomerRepository Customers { get; }

    public IClock Clock { get; }

    public IEnumerable<IOrderValidator> Validators { get; }
}

public interface IRule
{
}

public sealed class Rule1 : IRule
{
}

public sealed class Rule2 : IRule
{
}

public sealed class Rule3 : IRule
{
}

public sealed class Rule4 : IRule
{
}

public sealed class Rule5 : IRule
{
}

public interface IRepository<T>
{
}

public sealed class Repository<T> : IRepository<T>
{
    public Repository(IClock clock) => Clock = clock;

    public IClock Clock { get; }
}

public sealed class Order
{
}

public interface IPaymentGateway
{
}

public sealed class StripeGateway : IPaymentGateway
{
}

public sealed class PaypalGateway : IPaymentGateway
{
}

public interface ILogSink
{
}

public sealed class ConsoleSink : ILogSink
{
}

public sealed class Level9
{
    public Level9(IClock clock) => Clock = clock;

    public IClock Clock { get; }
}

public sealed class Level8(Level9 next, ILogSink sink)
{
    public Level9 Next { get; } = next;

    public ILogSink Sink { get; } = sink;
}

public sealed class Level7(Level8 next, IPriceCalculator calculator)
{
    public Level8 Next { get; } = next;

    public IPriceCalculator Calculator { get; } = calculator;
}

public sealed class Level6(Level7 next, IClock clock)
{
    public Level7 Next { get; } = next;

    public IClock Clock { get; } = clock;
}

public sealed class Level5(Level6 next, ILogSink sink)
{
    public Level6 Next { get; } = next;

    public ILogSink Sink { get; } = sink;
}

public sealed class Level4(Level5 next, IPriceCalculator calculator)
{
    public Level5 Next { get; } = next;

    public IPriceCalculator Calculator { get; } = calculator;
}

public sealed class Level3(Level4 next, IClock clock)
{
    public Level4 Next { get; } = next;

    public IClock Clock { get; } = clock;
}

public sealed class Level2(Level3 next, ILogSink sink)
{
    public Level3 Next { get; } = next;

    public ILogSink Sink { get; } = sink;
}

public sealed class Level1(Level2 next, IPriceCalculator calculator)
{
    public Level2 Next { get; } = next;

    public IPriceCalculator Calculator { get; } = calculator;
}

public sealed class Level0(Level1 next, IClock clock)
{
    public Level1 Next { get; } = next;

    public IClock Clock { get; } = clock;
}

public interface IColdService
{
}

public sealed class Cold0(IClock clock) : IColdService
{
    public IClock Clock { get; } = clock;
}

public sealed class Cold1(IClock clock, ILogSink sink) : IColdService
{
    public IClock Clock { get; } = clock;

    public ILogSink Sink { get; } = sink;
}

public sealed class Cold2(IPriceCalculator calculator) : IColdService
{
    public IPriceCalculator Calculator { get; } = calculator;
}

public sealed class Cold3(IClock clock, IPriceCalculator calculator, ILogSink sink) : IColdService
{
    public IClock Clock { get; } = clock;

    public IPriceCalculator Calculator { get; } = calculator;

    public ILogSink Sink { get; } = sink;
}

public sealed class Cold4 : IColdService
{
}
