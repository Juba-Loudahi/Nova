namespace Nova.DI;

public interface IServiceProviderIsService
{
    bool IsService(Type serviceType);
}

public interface IServiceProviderIsKeyedService : IServiceProviderIsService
{
    bool IsKeyedService(Type serviceType, object? serviceKey);
}
