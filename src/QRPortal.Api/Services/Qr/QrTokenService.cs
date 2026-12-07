using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using QRPortal.Api.Configuration;
using QRPortal.Api.Exceptions;

namespace QRPortal.Api.Services.Qr;

/// <summary>
/// The secret in the printed QR URL. 128 bits from the operating system's CSPRNG, hex encoded (32 characters): unpredictable,
/// unrelated to any id or sequence, and the only thing the QR code carries ({PublicBaseUrl}/qr/{token}). Uniqueness is
/// guaranteed by the unique index on app.QrPanel.QrToken, not by the generator.
/// </summary>
public interface IQrTokenService
{
    string Generate();
    /// <summary>Cheap shape check done before any database lookup (same rule the public scan endpoint applies).</summary>
    bool IsWellFormed(string? token);
    /// <summary>The full URL to encode in the QR image. Throws if the public base URL is not configured.</summary>
    string BuildUrl(string token);
}

public sealed class QrTokenService(IOptions<QrOptions> options) : IQrTokenService
{
    public string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public bool IsWellFormed(string? token) =>
        token is { Length: >= 8 and <= 64 } && token.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'));

    public string BuildUrl(string token)
    {
        if (!IsWellFormed(token)) throw new ArgumentException("Not a valid QR token.", nameof(token));
        var b = options.Value.PublicBaseUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(b) || !Uri.TryCreate(b, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(uri.Query))
            throw new AppException("The public portal URL is not configured (Qr:PublicBaseUrl), so QR codes cannot be rendered yet.", StatusCodes.Status409Conflict);
        return $"{b}/qr/{token}";
    }
}
