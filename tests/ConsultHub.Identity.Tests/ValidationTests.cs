using ConsultHub.Identity.Services;
using ConsultHub.Shared.Errors;

namespace ConsultHub.Identity.Tests;

public class ValidationTests
{
    [Theory]
    [InlineData("a@b.co")]
    [InlineData("  person@example.com  ")]
    public void Valid_emails_are_accepted_and_trimmed(string input) =>
        Assert.Equal(input.Trim(), Validation.Email(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("Name <a@b.co>")]
    [InlineData("a@localhost")]
    public void Invalid_emails_are_rejected(string? input) =>
        Assert.Throws<AppException>(() => Validation.Email(input));

    [Theory]
    [InlineData("Passw0rd!!!", true)]
    [InlineData("short1", false)]
    [InlineData("nodigitsHEREabc", false)]
    [InlineData("1234567890123", false)]
    public void Password_policy(string input, bool valid)
    {
        if (valid) Assert.Equal(input, Validation.Password(input));
        else Assert.Throws<AppException>(() => Validation.Password(input));
    }

    [Theory]
    [InlineData(null, "individual")]
    [InlineData("Student", "student")]
    [InlineData("parent", "parent")]
    public void Sign_up_role_defaults_and_normalises(string? input, string expected) =>
        Assert.Equal(expected, Validation.SignUpRole(input));

    [Theory]
    [InlineData("super_admin")]
    [InlineData("expert")]
    [InlineData("college_admin")]
    public void Privileged_roles_cannot_be_self_selected(string role) =>
        Assert.Throws<AppException>(() => Validation.SignUpRole(role));
}
