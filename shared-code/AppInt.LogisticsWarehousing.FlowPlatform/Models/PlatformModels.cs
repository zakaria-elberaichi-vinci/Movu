namespace AppInt.LogisticsWarehousing.FlowPlatform.Models;

public sealed record RequestExecutionMetadata(
    string CorrelationId,
    string TraceId);

public sealed class MapperStorageOptions
{
    public string? ManagedIdentityClientId { get; set; }

    public string? DefaultAccountName { get; set; }
}

public static class FormatNames
{
    public const string Json = "json";
    public const string Xml = "xml";
}

public static class MapperPlatformMetadata
{
    public const string ContractVersion = "1.0.0";
}
