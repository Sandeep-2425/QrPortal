using System.Text.RegularExpressions;
using QRPortal.Api.Exceptions;

namespace QRPortal.Api.Services;

/// <summary>Input rules shared by self-registration and administrator account creation.</summary>
public static partial class ContactRules
{
    /// <summary>3-100 characters: letters, digits and . _ - @, starting with a letter or digit.</summary>
    public const string LoginIdPattern = "^[A-Za-z0-9][A-Za-z0-9._@-]{2,99}$";
    public const string LoginIdMessage = "Login ID must be 3-100 characters: letters, digits and . _ - @, starting with a letter or digit.";
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
    public const string MobileMessage = "Enter a valid mobile number: 10 to 15 digits, optionally starting with +.";

    [GeneratedRegex(@"^\+?[0-9]{10,15}$")] private static partial Regex MobileRegex();

    /// <summary>Strips spaces, dashes, dots and brackets, so "+91 98765-43210" and "+919876543210" are the same number.
    /// Returns null for an empty value; throws a field error when what is left is not 10-15 digits.</summary>
    public static string? NormalizeMobile(string? mobile)
    {
        if (string.IsNullOrWhiteSpace(mobile)) return null;
        var m = new string(mobile.Where(c => !char.IsWhiteSpace(c) && c is not '-' and not '.' and not '(' and not ')').ToArray());
        return MobileRegex().IsMatch(m) ? m : throw new FieldException("mobile", MobileMessage);
    }
}
