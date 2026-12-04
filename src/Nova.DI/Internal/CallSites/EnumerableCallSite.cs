namespace Nova.DI.Internal;

internal sealed class EnumerableCallSite : ServiceCallSite
{
    public EnumerableCallSite(Type itemType, ServiceCallSite[] items)
        : this(ResultCache.None(typeof(IEnumerable<>).MakeGenericType(itemType)), itemType, items)
    {
    }

    public EnumerableCallSite(ResultCache cache, Type itemType, ServiceCallSite[] items)
        : base(cache)
    {
        ServiceType = typeof(IEnumerable<>).MakeGenericType(itemType);
        ItemType = itemType;
        Items = items;
    }

    public override Type ServiceType { get; }

    public override Type? ImplementationType => ItemType.MakeArrayType();

    public override CallSiteKind Kind => CallSiteKind.Enumerable;

    public Type ItemType { get; }

    public ServiceCallSite[] Items { get; }
}
