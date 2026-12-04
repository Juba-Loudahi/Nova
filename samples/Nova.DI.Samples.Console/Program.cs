using Nova.DI;
using Nova.DI.Samples.Console;

var services = new ServiceCollection();
services.AddSingleton<IClock, SystemClock>();
services.AddScoped<AppDbContext>();
services.AddScoped<IOrderRepository, SqlOrderRepository>();
services.AddSingleton<IOrderValidator, StockValidator>();
services.AddSingleton<IOrderValidator, PriceValidator>();
services.AddTransient<IOrderService, OrderService>();
services.Decorate<IOrderService, LoggingOrderService>();
services.AddKeyedSingleton<INotifier, EmailNotifier>("email");
services.AddKeyedSingleton<INotifier, SmsNotifier>("sms");

await using var provider = services.BuildServiceProvider();
Console.WriteLine($"Container built in {provider.BuildDuration.TotalMilliseconds:F2} ms, {provider.Diagnostics.Registrations.Count} registrations validated.");
Console.WriteLine();

for (var request = 1; request <= 2; request++)
{
    await using var scope = provider.CreateScope();
    var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
    await orders.PlaceAsync(new Order(40 + request, Quantity: 3));
    var notifier = scope.ServiceProvider.GetRequiredKeyedService<INotifier>(request == 1 ? "email" : "sms");
    notifier.Notify($"order {40 + request} confirmed");
}

Console.WriteLine();
Console.WriteLine("Dependency tree of IOrderService:");
Print(provider.Diagnostics.DescribeDependencyTree(typeof(IOrderService)), string.Empty);

Console.WriteLine();
Console.WriteLine("Static analysis:");
foreach (var finding in provider.Diagnostics.Analyze())
{
    Console.WriteLine($"  [{finding.Severity}] {finding.Code} {finding.Service}: {finding.Message}");
}

var statistics = provider.Diagnostics.GetStatistics();
Console.WriteLine();
Console.WriteLine($"Scopes created: {statistics.ScopesCreated}, disposed: {statistics.ScopesDisposed}, resolved service types: {statistics.ResolvedServiceTypes}, compiled: {statistics.CompiledServiceTypes}.");

Console.WriteLine();
Console.WriteLine("What Nova.DI refuses at startup:");
var broken = new ServiceCollection();
broken.AddScoped<AppDbContext>();
broken.AddSingleton<ProductCache>();
broken.AddTransient<IOrderService, OrderService>();
try
{
    broken.BuildServiceProvider();
}
catch (AggregateException exception)
{
    foreach (var inner in exception.InnerExceptions)
    {
        Console.WriteLine($"  {inner.GetType().Name}: {inner.Message}");
    }
}

static void Print(DependencyNode node, string indent)
{
    var implementation = node.Implementation is null || node.Implementation == node.Service ? string.Empty : $" -> {node.Implementation}";
    var key = node.Key is null ? string.Empty : $" [key {node.Key}]";
    Console.WriteLine($"{indent}{node.Service}{implementation} ({node.Lifetime}){key}");
    foreach (var child in node.Dependencies)
    {
        Print(child, indent + "    ");
    }
}
