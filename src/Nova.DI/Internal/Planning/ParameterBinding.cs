using System.Reflection;

namespace Nova.DI.Internal;

internal enum ParameterBindingKind
{
    Service,
    ServiceKey,
}

internal readonly struct ParameterBinding
{
    private const string ServiceKeyAttributeName = "ServiceKeyAttribute";
    private const string FromKeyedServicesAttributeName = "FromKeyedServicesAttribute";

    private ParameterBinding(ParameterBindingKind kind, ServiceIdentifier identifier, bool explicitKey)
    {
        Kind = kind;
        Identifier = identifier;
        HasKeyAttribute = explicitKey;
    }

    public ParameterBindingKind Kind { get; }

    public ServiceIdentifier Identifier { get; }

    public bool HasKeyAttribute { get; }

    public static ParameterBinding Of(ParameterInfo parameter, object? requestedKey)
    {
        foreach (var attribute in parameter.GetCustomAttributes(false))
        {
            if (attribute is ServiceKeyAttribute || attribute.GetType().Name == ServiceKeyAttributeName)
            {
                return new ParameterBinding(ParameterBindingKind.ServiceKey, new ServiceIdentifier(parameter.ParameterType), true);
            }

            if (attribute is FromKeyedServicesAttribute nova)
            {
                var key = nova.InheritKey ? requestedKey : nova.Key;
                return new ParameterBinding(ParameterBindingKind.Service, new ServiceIdentifier(parameter.ParameterType, key), true);
            }

            if (attribute.GetType().Name == FromKeyedServicesAttributeName)
            {
                return new ParameterBinding(ParameterBindingKind.Service, new ServiceIdentifier(parameter.ParameterType, ForeignKey(attribute, requestedKey)), true);
            }
        }

        return new ParameterBinding(ParameterBindingKind.Service, new ServiceIdentifier(parameter.ParameterType), false);
    }

    private static object? ForeignKey(object attribute, object? requestedKey)
    {
        var type = attribute.GetType();
        var key = type.GetProperty("Key")?.GetValue(attribute);
        var mode = type.GetProperty("LookupMode")?.GetValue(attribute)?.ToString();
        return mode switch
        {
            "InheritKey" => requestedKey,
            "NullKey" => null,
            _ => key,
        };
    }
}
