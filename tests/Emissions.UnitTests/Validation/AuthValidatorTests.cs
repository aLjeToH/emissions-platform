using Emissions.Application.Auth;
using FluentValidation.TestHelper;

namespace Emissions.UnitTests.Validation;

public class AuthValidatorTests
{
    private const string GoodPassword = "Valid-Pass1";

    [Fact]
    public void Register_with_valid_email_and_password_passes()
    {
        new RegisterRequestValidator()
            .TestValidate(new RegisterRequest("analyst@example.test", GoodPassword))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Register_rejects_bad_email(string email)
    {
        new RegisterRequestValidator()
            .TestValidate(new RegisterRequest(email, GoodPassword))
            .ShouldHaveValidationErrorFor(r => r.Email);
    }

    [Fact]
    public void Register_rejects_short_password()
    {
        new RegisterRequestValidator()
            .TestValidate(new RegisterRequest("analyst@example.test", "Ab1!"))
            .ShouldHaveValidationErrorFor(r => r.Password);
    }

    [Fact]
    public void Login_requires_password()
    {
        new LoginRequestValidator()
            .TestValidate(new LoginRequest("analyst@example.test", ""))
            .ShouldHaveValidationErrorFor(r => r.Password);
    }

    [Fact]
    public void Refresh_token_may_be_empty_because_browsers_send_it_in_a_cookie()
    {
        new RefreshRequestValidator().TestValidate(new RefreshRequest(null)).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Refresh_token_longer_than_200_characters_is_rejected()
    {
        new RefreshRequestValidator()
            .TestValidate(new RefreshRequest(new string('x', 201)))
            .ShouldHaveValidationErrorFor(r => r.RefreshToken);
    }
}
