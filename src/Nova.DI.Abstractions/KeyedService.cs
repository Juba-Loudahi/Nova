namespace Nova.DI;

public static class KeyedService
{
    public static object AnyKey { get; } = new AnyKeyObject();

    private sealed class AnyKeyObject
    {
        public override string ToString() => "*";
    }
}
