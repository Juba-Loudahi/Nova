namespace Nova.DI.Dashboard.Sample;

public interface IClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}

public sealed class AppDbContext : IDisposable
{
    public void Dispose()
    {
    }
}

public interface IRepository<T>
{
}

public sealed class EfRepository<T>(AppDbContext db) : IRepository<T>
{
    public AppDbContext Db { get; } = db;
}

public sealed class Order
{
}

public sealed class Customer
{
}

public interface IOrderValidator
{
}

public sealed class StockValidator : IOrderValidator
{
}

public sealed class PriceValidator(IClock clock) : IOrderValidator
{
    public IClock Clock { get; } = clock;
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

public interface IOrderService
{
}

public sealed class OrderService(
    IRepository<Order> orders,
    IRepository<Customer> customers,
    IClock clock,
    IEnumerable<IOrderValidator> validators,
    [FromKeyedServices("stripe")] IPaymentGateway payments) : IOrderService
{
    public IRepository<Order> Orders { get; } = orders;

    public IRepository<Customer> Customers { get; } = customers;

    public IClock Clock { get; } = clock;

    public IEnumerable<IOrderValidator> Validators { get; } = validators;

    public IPaymentGateway Payments { get; } = payments;
}

public sealed class AuditedOrderService(IOrderService inner, IClock clock) : IOrderService
{
    public IOrderService Inner { get; } = inner;

    public IClock Clock { get; } = clock;
}

public sealed class ReportFormatter
{
}

public sealed class ProductCache(AppDbContext db)
{
    public AppDbContext Db { get; } = db;
}

public sealed class DailyReport(ReportFormatter formatter)
{
    public ReportFormatter Formatter { get; } = formatter;
}

public sealed class InvoiceService(IRepository<Order> orders, ITaxCalculator taxes)
{
    public IRepository<Order> Orders { get; } = orders;

    public ITaxCalculator Taxes { get; } = taxes;
}

public interface ITaxCalculator
{
}

public sealed class Ping(Pong pong)
{
    public Pong Pong { get; } = pong;
}

public sealed class Pong(Ping ping)
{
    public Ping Ping { get; } = ping;
}

public sealed class TempFile : IDisposable
{
    public void Dispose()
    {
    }
}

public static class ShopRegistrations
{
    public static ServiceCollection Healthy()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<AppDbContext>();
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddSingleton<IOrderValidator, StockValidator>();
        services.AddSingleton<IOrderValidator, PriceValidator>();
        services.AddKeyedTransient<IPaymentGateway, StripeGateway>("stripe");
        services.AddKeyedTransient<IPaymentGateway, PaypalGateway>("paypal");
        services.AddTransient<IOrderService, OrderService>();
        services.Decorate<IOrderService, AuditedOrderService>();
        return services;
    }

    public static ServiceCollection Misconfigured()
    {
        var services = Healthy();
        services.AddSingleton<ProductCache>();
        services.AddTransient<ReportFormatter>();
        services.AddSingleton<DailyReport>();
        services.AddScoped<InvoiceService>();
        services.AddTransient<Ping>();
        services.AddTransient<Pong>();
        services.AddTransient<TempFile>();
        return services;
    }
}
