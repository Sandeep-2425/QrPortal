namespace QRPortal.Api.Configuration;

/// <summary>Non-secret database tuning. The connection string itself lives in ConnectionStrings:QRPortalDb.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public const string ConnectionStringName = "QRPortalDb";

    public int CommandTimeoutSeconds { get; set; } = 30;
    public int MaxRetryCount { get; set; } = 3;
    public bool EnableSensitiveDataLogging { get; set; } = false;
}
