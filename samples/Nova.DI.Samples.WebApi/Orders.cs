using System.Collections.Concurrent;
using System.Diagnostics;

namespace Nova.DI.Samples.WebApi;

public sealed record OrderDto(int Id, string Product, int Quantity, decimal Total, string PaidWith, DateTimeOffset PlacedAt, Guid Request);

public sealed record PlaceOrder(string Product, int Quantity, string Gateway = "stripe");

public sealed class RequestContext : IDisposable
{
    public Guid Id { get; } = Guid.NewGuid();

    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}

public sealed class OrderDatabase
{
    private int _nextId;

    public ConcurrentDictionary<int, OrderDto> Orders { get; } = new();

    public int NextId() => Interlocked.Increment(ref _nextId);
}

public interface IOrderStore
{
    OrderDto Add(PlaceOrder order, decimal total, string gateway);

    IReadOnlyList<OrderDto> All();
}

public sealed class InMemoryOrderStore(OrderDatabase database, RequestContext request, TimeProvider time) : IOrderStore
{
    public OrderDto Add(PlaceOrder order, decimal total, string gateway)
    {
        var dto = new OrderDto(database.NextId(), order.Product, order.Quantity, total, gateway, time.GetUtcNow(), request.Id);
        database.Orders[dto.Id] = dto;
        return dto;
    }

    public IReadOnlyList<OrderDto> All() => [.. database.Orders.Values.OrderBy(o => o.Id)];
}

public interface IPaymentGateway
{
    string Name { get; }

    decimal Charge(decimal amount);
}

public sealed class StripeGateway : IPaymentGateway
{
    public string Name => "stripe";

    public decimal Charge(decimal amount) => amount * 1.014m + 0.25m;
}

public sealed class PaypalGateway : IPaymentGateway
{
    public string Name => "paypal";

    public decimal Charge(decimal amount) => amount * 1.029m + 0.35m;
}

public interface IOrderService
{
    OrderDto Place(PlaceOrder order);

    IReadOnlyList<OrderDto> List();
}

public sealed class OrderService(IOrderStore store, IKeyedServiceProvider gateways) : IOrderService
{
    public OrderDto Place(PlaceOrder order)
    {
        var gateway = gateways.GetKeyedService(typeof(IPaymentGateway), order.Gateway) as IPaymentGateway
            ?? throw new ArgumentException($"Unknown payment gateway '{order.Gateway}'.", nameof(order));
        return store.Add(order, gateway.Charge(order.Quantity * 9.99m), gateway.Name);
    }

    public IReadOnlyList<OrderDto> List() => store.All();
}

public sealed class TimedOrderService(IOrderService inner, ILogger<TimedOrderService> logger) : IOrderService
{
    public OrderDto Place(PlaceOrder order)
    {
        var started = Stopwatch.GetTimestamp();
        var result = inner.Place(order);
        logger.LogInformation("Order {Id} placed in {Elapsed} ms", result.Id, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }

    public IReadOnlyList<OrderDto> List() => inner.List();
}

public sealed class OrderCleanupWorker(IServiceScopeFactory scopes, ILogger<OrderCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using var scope = scopes.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IOrderStore>();
            logger.LogInformation("{Count} orders in store", store.All().Count);
        }
    }
}
