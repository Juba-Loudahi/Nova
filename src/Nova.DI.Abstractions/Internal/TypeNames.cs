using System.Collections.Concurrent;
using System.Text;

namespace Nova.DI.Internal;

internal static class TypeNames
{
    private static readonly ConcurrentDictionary<Type, string> Cache = new();

    public static string Of(Type type) => Cache.GetOrAdd(type, static t => Build(t));

    private static string Build(Type type)
    {
        if (type.IsArray)
        {
            return Of(type.GetElementType()!) + "[]";
        }

        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var name = type.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            name = name[..tick];
        }

        var builder = new StringBuilder(name).Append('<');
        var arguments = type.GetGenericArguments();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(type.IsGenericTypeDefinition ? "," : ", ");
            }

            if (!type.IsGenericTypeDefinition)
            {
                builder.Append(Of(arguments[i]));
            }
        }

        return builder.Append('>').ToString();
    }
}
