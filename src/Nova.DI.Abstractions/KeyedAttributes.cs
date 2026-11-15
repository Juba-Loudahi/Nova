namespace Nova.DI;

[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class ServiceKeyAttribute : Attribute
{
}

[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class FromKeyedServicesAttribute : Attribute
{
    public FromKeyedServicesAttribute(object? key)
    {
        Key = key;
    }

    public FromKeyedServicesAttribute()
    {
        InheritKey = true;
    }

    public object? Key { get; }

    public bool InheritKey { get; }
}
