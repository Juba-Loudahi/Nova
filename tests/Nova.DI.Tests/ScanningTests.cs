using Nova.DI.Tests.Scanned;

namespace Nova.DI.Tests;

public sealed class ScanningTests
{
    [Fact]
    public void Attributed_services_are_registered_with_their_lifetime()
    {
        var services = new ServiceCollection();
        services.AddAttributedServices(typeof(ScanningTests).Assembly);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<TimedClock>(provider.GetRequiredService<IScannedClock>());
        Assert.Same(provider.GetRequiredService<IScannedClock>(), provider.GetRequiredService<IScannedClock>());
        Assert.IsType<ScannedUnitOfWork>(scope.ServiceProvider.GetRequiredService<IScannedUnitOfWork>());
        Assert.IsType<ScannedEmail>(provider.GetRequiredKeyedService<IScannedSender>("email"));
        Assert.IsType<ScannedSms>(provider.GetRequiredKeyedService<IScannedSender>("sms"));
    }

    [Fact]
    public void Attributed_decorators_are_applied()
    {
        var services = new ServiceCollection();
        services.AddAttributedServices(typeof(ScanningTests).Assembly);
        using var provider = services.BuildServiceProvider();

        Assert.IsType<TimedClock>(provider.GetRequiredService<IScannedClock>());
        Assert.IsType<ScannedClock>(((TimedClock)provider.GetRequiredService<IScannedClock>()).Inner);
    }

    [Fact]
    public void Convention_registers_IName_for_Name()
    {
        var services = new ServiceCollection();
        services.AddByConvention(typeof(ScanningTests).Assembly, ServiceLifetime.Scoped, t => t.Namespace == typeof(ConventionService).Namespace);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<ConventionService>(scope.ServiceProvider.GetRequiredService<IConventionService>());
        Assert.Null(scope.ServiceProvider.GetService<IUnrelatedContract>());
    }

    [Fact]
    public void Implementations_of_a_contract_are_collected()
    {
        var services = new ServiceCollection();
        services.AddImplementationsOf<IScannedRule>(typeof(ScanningTests).Assembly, ServiceLifetime.Singleton);
        services.AddImplementationsOf(typeof(IScannedHandler<>), typeof(ScanningTests).Assembly);
        using var provider = services.BuildServiceProvider();

        Assert.Equal(2, provider.GetServices<IScannedRule>().Count());
        Assert.IsType<OrderHandler>(Assert.Single(provider.GetServices<IScannedHandler<Order>>()));
    }
}
