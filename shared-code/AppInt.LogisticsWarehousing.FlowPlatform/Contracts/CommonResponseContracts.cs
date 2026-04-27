namespace AppInt.LogisticsWarehousing.FlowPlatform.Contracts;

public sealed record ErrorDescriptor(
    string Code,
    string Message,
    IReadOnlyList<ErrorDetail> Details);

public sealed record ErrorDetail(
    string Target,
    string Message,
    string? Value = null);

public static class ResponseStatuses
{
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
}
