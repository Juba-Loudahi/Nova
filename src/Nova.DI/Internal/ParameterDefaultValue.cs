using System.Reflection;

namespace Nova.DI.Internal;

internal static class ParameterDefaultValue
{
    public static bool TryGet(ParameterInfo parameter, out object? value)
    {
        if (!parameter.HasDefaultValue)
        {
            value = null;
            return false;
        }

        value = parameter.DefaultValue;
        var type = parameter.ParameterType;
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        if (value is null || value is DBNull || value is Missing)
        {
            value = type.IsValueType && Nullable.GetUnderlyingType(type) is null
                ? Activator.CreateInstance(type)
                : null;
            return true;
        }

        if (underlying.IsEnum && value.GetType() != underlying)
        {
            value = Enum.ToObject(underlying, value);
        }

        return true;
    }
}
