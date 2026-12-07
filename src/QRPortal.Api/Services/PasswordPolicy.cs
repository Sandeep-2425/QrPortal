namespace QRPortal.Api.Services;

public static class PasswordPolicy
{
    public const int MaxLength = 128; // caps hashing cost for hostile input

    /// <summary>Returns a user-facing error message, or null when the password is acceptable.</summary>
    public static string? Validate(string? password, string userName, int minLength)
    {
        if (string.IsNullOrEmpty(password)) return "Password is required.";
        if (password.Length < minLength) return $"Password must be at least {minLength} characters.";
        if (password.Length > MaxLength) return $"Password must be at most {MaxLength} characters.";

        var classes = (password.Any(char.IsLower) ? 1 : 0) + (password.Any(char.IsUpper) ? 1 : 0)
                    + (password.Any(char.IsDigit) ? 1 : 0) + (password.Any(c => !char.IsLetterOrDigit(c)) ? 1 : 0);
        if (classes < 3) return "Password must contain at least three of: lowercase, uppercase, digit, symbol.";

        if (userName.Length >= 3 && password.Contains(userName, StringComparison.OrdinalIgnoreCase))
            return "Password must not contain the user name.";
        return null;
    }
}
