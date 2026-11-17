namespace Nova.DI.Internal;

internal readonly struct ServiceIdentifier : IEquatable<ServiceIdentifier>
{
    public ServiceIdentifier(Type serviceType, object? serviceKey = null)
    {
        ServiceType = serviceType;
        ServiceKey = serviceKey;
    }

    public Type ServiceType { get; }

    public object? ServiceKey { get; }

    public bool IsKeyed => ServiceKey is not null;

    public static bool operator ==(ServiceIdentifier left, ServiceIdentifier right) => left.Equals(right);

    public static bool operator !=(ServiceIdentifier left, ServiceIdentifier right) => !left.Equals(right);

    public bool Equals(ServiceIdentifier other)
    {
        if (ServiceType != other.ServiceType)
        {
            return false;
        }

        if (ServiceKey is null)
        {
            return other.ServiceKey is null;
        }

        return ServiceKey.Equals(other.ServiceKey);
    }

    public override bool Equals(object? obj) => obj is ServiceIdentifier other && Equals(other);

    public override int GetHashCode()
        => ServiceKey is null ? ServiceType.GetHashCode() : unchecked((ServiceType.GetHashCode() * 397) ^ ServiceKey.GetHashCode());

    public override string ToString()
        => ServiceKey is null ? TypeNames.Of(ServiceType) : $"{TypeNames.Of(ServiceType)}[{ServiceKey}]";

    public ServiceIdentifier WithType(Type serviceType) => new(serviceType, ServiceKey);
}
