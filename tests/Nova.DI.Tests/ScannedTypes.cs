namespace Nova.DI.Tests.Scanned;

public interface IScannedClock
{
}

public interface IScannedUnitOfWork
{
}

public interface IScannedSender
{
}

public interface IScannedRule
{
}

public interface IScannedHandler<T>
{
}

public interface IConventionService
{
}

public interface IUnrelatedContract
{
}

[Service(ServiceLifetime.Singleton)]
public sealed class ScannedClock : IScannedClock
{
}

[Decorator(typeof(IScannedClock))]
public sealed class TimedClock : IScannedClock
{
    public TimedClock(IScannedClock inner) => Inner = inner;

    public IScannedClock Inner { get; }
}

[Service(ServiceLifetime.Scoped)]
public sealed class ScannedUnitOfWork : IScannedUnitOfWork
{
}

[Service(ServiceLifetime.Transient, Key = "email")]
public sealed class ScannedEmail : IScannedSender
{
}

[Service(ServiceLifetime.Transient, Key = "sms", ServiceType = typeof(IScannedSender))]
public sealed class ScannedSms : IScannedSender
{
}

public sealed class MinimumAgeRule : IScannedRule
{
}

public sealed class StockRule : IScannedRule
{
}

public sealed class OrderHandler : IScannedHandler<Nova.DI.Tests.Order>
{
}

public sealed class ConventionService : IConventionService, IUnrelatedContract
{
}
