using Nova.DI.Interop;
using Nova.DI.Samples.WebApi;

var builder = WebApplication.CreateBuilder(args);

builder.UseNovaDI(configure: container =>
{
    Nova.DI.ServiceCollectionDecorationExtensions.Decorate<IOrderService, TimedOrderService>(container);
});

builder.Services.AddControllers();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<RequestContext>();
builder.Services.AddScoped<IOrderStore, InMemoryOrderStore>();
builder.Services.AddSingleton<OrderDatabase>();
builder.Services.AddTransient<IOrderService, OrderService>();
builder.Services.AddKeyedSingleton<IPaymentGateway, StripeGateway>("stripe");
builder.Services.AddKeyedSingleton<IPaymentGateway, PaypalGateway>("paypal");
builder.Services.AddHostedService<OrderCleanupWorker>();

var app = builder.Build();
app.MapControllers();

app.MapGet("/", () => Results.Redirect("/orders"));

app.MapGet("/nova/diagnostics", (IServiceProvider services) =>
{
    var container = services.GetNovaContainer()!;
    return Results.Ok(new
    {
        statistics = container.Diagnostics.GetStatistics(),
        findings = container.Diagnostics.Analyze().Where(f => f.Severity != Nova.DI.FindingSeverity.Info),
    });
});

app.MapGet("/nova/graph", (IServiceProvider services) =>
    Results.Text(services.GetNovaContainer()!.Diagnostics.ExportGraphviz(), "text/vnd.graphviz"));

app.MapGet("/nova/tree/orders", (IServiceProvider services) =>
    Results.Ok(services.GetNovaContainer()!.Diagnostics.DescribeDependencyTree(typeof(IOrderService))));

app.Run();
