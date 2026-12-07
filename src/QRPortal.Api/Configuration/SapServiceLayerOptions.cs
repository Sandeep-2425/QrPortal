namespace QRPortal.Api.Configuration;

/// <summary>
/// Settings for the SAP Business One Service Layer. Nothing is defaulted: BaseUrl, CompanyDb,
/// UserName and Password must be supplied via environment variables / user-secrets
/// (e.g. SapServiceLayer__BaseUrl). Bound only; the SAP client is built in a later phase.
/// </summary>
public sealed class SapServiceLayerOptions
{
    public const string SectionName = "SapServiceLayer";

    public string BaseUrl { get; set; } = string.Empty;
    public string CompanyDb { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Set false only for self-signed certificates in non-production environments.</summary>
    public bool ValidateServerCertificate { get; set; } = true;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(CompanyDb) &&
        !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrWhiteSpace(Password);
}
