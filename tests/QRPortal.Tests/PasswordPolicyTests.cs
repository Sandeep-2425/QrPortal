using QRPortal.Api.Services;

namespace QRPortal.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Correct-Horse-42", true)]
    [InlineData("Abcdefgh1!", true)]
    [InlineData("short1A!", false)]                  // too short (min 10)
    [InlineData("alllowercaseletters", false)]       // one character class
    [InlineData("lowercase and UPPERCASE", true)]    // lower + upper + symbol(space)
    [InlineData("lowercaseANDUPPERCASE", false)]     // only two classes
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Validates_length_and_complexity(string? password, bool ok) =>
        Assert.Equal(ok, PasswordPolicy.Validate(password, "someuser", 10) is null);

    [Fact]
    public void Rejects_passwords_containing_the_user_name() =>
        Assert.NotNull(PasswordPolicy.Validate("Xx-sandeep-99-Yy", "Sandeep", 10));

    [Fact]
    public void Rejects_overlong_passwords() =>
        Assert.NotNull(PasswordPolicy.Validate(new string('a', 129) + "A1!", "u", 10));
}
