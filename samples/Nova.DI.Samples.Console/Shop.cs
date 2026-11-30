namespace Nova.DI.Samples.Console;

public sealed record Order(int Id, int Quantity);

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.Now;
}

public sealed class AppDbContext : IAsyncDisposable, IDisposable
{
    private static int _created;

    public AppDbContext()
    {
        Id = Interlocked.Increment(ref _created);
        System.Console.WriteLine($"  AppDbContext #{Id} opened");
    }

    public int Id { get; }

    public ValueTask DisposeAsync()
    {
        System.Console.WriteLine($"  AppDbContext #{Id} disposed asynchronously");
        return ValueTask.CompletedTask;
    }

    public void Dispose() => System.Console.WriteLine($"  AppDbContext #{Id} disposed");
}

public interface IOrderRepository
{
    Task SaveAsync(Order order);
}

public sealed class SqlOrderRepository(AppDbContext db) : IOrderRepository
{
    public Task SaveAsync(Order order)
    {
        System.Console.WriteLine($"  order {order.Id} saved with AppDbContext #{db.Id}");
        return Task.CompletedTask;
    }
}

public interface IOrderValidator
{
    bool Validate(Order order);
}

public sealed class StockValidator : IOrderValidator
{
    public bool Validate(Order order) => order.Quantity <= 10;
}

public sealed class PriceValidator : IOrderValidator
{
    public bool Validate(Order order) => order.Quantity > 0;
}

public interface IOrderService
{
    Task PlaceAsync(Order order);
}

public sealed class OrderService(IOrderRepository repository, IClock clock, IEnumerable<IOrderValidator> validators) : IOrderService
{
    public async Task PlaceAsync(Order order)
    {
        if (validators.All(v => v.Validate(order)))
        {
            await repository.SaveAsync(order);
            System.Console.WriteLine($"  order {order.Id} placed at {clock.Now:T}");
        }
    }
}

public sealed class LoggingOrderService(IOrderService inner) : IOrderService
{
    public async Task PlaceAsync(Order order)
    {
        System.Console.WriteLine($"request: placing order {order.Id}");
        await inner.PlaceAsync(order);
    }
}

public interface INotifier
{
    void Notify(string message);
}

public sealed class EmailNotifier([ServiceKey] string channel) : INotifier
{
    public void Notify(string message) => System.Console.WriteLine($"  [{channel}] {message}");
}

public sealed class SmsNotifier([ServiceKey] string channel) : INotifier
{
    public void Notify(string message) => System.Console.WriteLine($"  [{channel}] {message}");
}

public sealed class ProductCache(AppDbContext db)
{
    public AppDbContext Db { get; } = db;
}
