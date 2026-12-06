using Emissions.Application.Users;
using FluentValidation.TestHelper;

namespace Emissions.UnitTests.Validation;

public class UserValidatorTests
{
    private readonly SetUserRolesRequestValidator _validator = new();

    [Theory]
    [InlineData("Analyst")]
    [InlineData("Admin")]
    [InlineData("Analyst", "Admin")]
    public void Known_roles_are_valid(params string[] roles)
    {
        _validator.TestValidate(new SetUserRolesRequest(roles)).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Empty_role_list_is_rejected()
    {
        _validator.TestValidate(new SetUserRolesRequest([])).ShouldHaveValidationErrorFor(r => r.Roles);
    }

    [Fact]
    public void Missing_role_list_is_rejected()
    {
        _validator.TestValidate(new SetUserRolesRequest(null)).ShouldHaveValidationErrorFor(r => r.Roles);
    }

    [Theory]
    [InlineData("Guest")]
    [InlineData("admin")]
    public void Unknown_role_is_rejected(string role)
    {
        _validator.TestValidate(new SetUserRolesRequest([role])).ShouldHaveValidationErrorFor("Roles[0]");
    }

    [Fact]
    public void Repeated_role_is_rejected()
    {
        _validator.TestValidate(new SetUserRolesRequest(["Admin", "Admin"])).ShouldHaveValidationErrorFor(r => r.Roles);
    }
}
