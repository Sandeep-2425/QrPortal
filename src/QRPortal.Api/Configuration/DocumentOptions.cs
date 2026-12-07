namespace QRPortal.Api.Configuration;

/// <summary>
/// Document upload rules (section "Documents"). The file size limit becomes an administrator setting later; until then it is configuration.
/// Both the API and the upload dialog read these, so the rules live in one place.
/// </summary>
public sealed class DocumentOptions
{
    public const string SectionName = "Documents";
    public int MaxFileSizeMb { get; set; } = 25;
    public string[] AllowedExtensions { get; set; } = [".pdf", ".jpg", ".jpeg", ".png", ".docx", ".xlsx", ".dwg"];

    public long MaxFileSizeBytes => (MaxFileSizeMb > 0 ? MaxFileSizeMb : 25) * 1024L * 1024L;
    public IReadOnlyList<string> NormalizedExtensions => AllowedExtensions
        .Select(e => (e ?? "").Trim().ToLowerInvariant()).Where(e => e.Length > 1).Select(e => e.StartsWith('.') ? e : "." + e).Distinct().ToList();
}
