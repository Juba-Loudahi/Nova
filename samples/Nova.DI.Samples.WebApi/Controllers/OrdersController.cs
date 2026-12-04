using Microsoft.AspNetCore.Mvc;

namespace Nova.DI.Samples.WebApi.Controllers;

[ApiController]
[Route("orders")]
public sealed class OrdersController(IOrderService orders, RequestContext request) : ControllerBase
{
    [HttpGet]
    public IReadOnlyList<OrderDto> Get() => orders.List();

    [HttpPost]
    public ActionResult<OrderDto> Post(PlaceOrder order)
    {
        var placed = orders.Place(order);
        Response.Headers["X-Request-Scope"] = request.Id.ToString();
        return Created($"/orders/{placed.Id}", placed);
    }

    [HttpGet("gateway/{name}")]
    public ActionResult<string> Gateway(string name, [Microsoft.Extensions.DependencyInjection.FromKeyedServices("stripe")] IPaymentGateway fallback, IServiceProvider services)
    {
        var gateway = services.GetKeyedService<IPaymentGateway>(name);
        return gateway is null ? NotFound($"No gateway '{name}', default is {fallback.Name}") : gateway.Name;
    }
}
