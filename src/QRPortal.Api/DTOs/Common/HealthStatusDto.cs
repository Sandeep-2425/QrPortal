namespace QRPortal.Api.DTOs.Common;

public sealed record HealthStatusDto(
    string Status,
    string Application,
    string Version,
    string Environment,
    DateTime TimestampUtc,
    IReadOnlyDictionary<string, string> Dependencies);
