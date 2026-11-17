namespace Nova.DI.Internal;

internal readonly record struct ServiceCacheKey(ServiceIdentifier Identifier, int DescriptorIndex, int Layer = 0)
{
    public const int NoDescriptor = -1;
}
