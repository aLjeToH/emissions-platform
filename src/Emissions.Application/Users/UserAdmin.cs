using Emissions.Application.Auth;
using Emissions.Application.Common;
using Emissions.Application.Common.Validation;
using FluentValidation;

namespace Emissions.Application.Users;

public sealed record UserDto(
    string Id,
    string Email,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LockedUntil);

public sealed class UserListQuery
{
    public const int MaxPageSize = 100;

    /// <summary>Part of the e-mail.</summary>
    public string? Search { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

/// <summary>Body of PUT /users/{id}/roles: the complete new set of roles.</summary>
public sealed record SetUserRolesRequest(IReadOnlyList<string>? Roles);

public sealed class UserListQueryValidator : AbstractValidator<UserListQuery>
{
    public UserListQueryValidator()
    {
        RuleFor(q => q.Search).MaximumLength(256);
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(UserListQuery.MaxPageSize);
    }
}

public sealed class SetUserRolesRequestValidator : AbstractValidator<SetUserRolesRequest>
{
    public SetUserRolesRequestValidator()
    {
        RuleFor(r => r.Roles)
            .NotEmpty().WithMessage("A user needs at least one role (Analyst or Admin).");
        RuleForEach(r => r.Roles)
            .Must(role => Roles.All.Contains(role))
            .WithMessage("Unknown role '{PropertyValue}'. Allowed: Analyst, Admin.");
        RuleFor(r => r.Roles)
            .Must(roles => roles!.Distinct(StringComparer.Ordinal).Count() == roles!.Count)
            .When(r => r.Roles is { Count: > 0 })
            .WithMessage("Roles must not repeat.");
    }
}

public enum SetRolesOutcome
{
    Updated,
    NotFound,

    /// <summary>An admin cannot remove the Admin role from their own account.</summary>
    CannotRemoveOwnAdmin,

    /// <summary>The Admin role cannot be removed from the last administrator.</summary>
    LastAdmin,
}

public sealed record SetRolesResult(SetRolesOutcome Outcome, UserDto? User);

/// <summary>User administration (Admin). A role change takes effect at the user's next token refresh.</summary>
public interface IUserAdminService
{
    Task<PagedResult<UserDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken);

    Task<SetRolesResult> SetRolesAsync(string userId, IReadOnlyList<string> roles, string actingUserId, CancellationToken cancellationToken);
}
