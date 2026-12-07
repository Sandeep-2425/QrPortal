namespace QRPortal.Api.Configuration;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string CookieName { get; set; } = "QRPortal.Auth";
    public int SessionHours { get; set; } = 8;
    public int LockoutThreshold { get; set; } = 5;       // consecutive failures before lockout
    public int LockoutMinutes { get; set; } = 15;
    public int MinPasswordLength { get; set; } = 10;
    public int LoginRequestsPerMinute { get; set; } = 10; // per client IP, login endpoint only
    public int RegistrationsPerHour { get; set; } = 10;   // per client IP, public self-registration only
}
