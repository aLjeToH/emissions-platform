using Emissions.Application.Auth;
using Emissions.Application.Common;
using Emissions.Application.Users;
using Emissions.Infrastructure.Persistence.App;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Emissions.Infrastructure.Identity;

internal sealed partial class UserAdminService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    ILogger<UserAdminService> logger) : IUserAdminService
{
    public async Task<PagedResult<UserDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            users = users.Where(u => u.Email != null && u.Email.Contains(search));
        }

        var total = await users.CountAsync(cancellationToken);
        var rows = await users
            .OrderBy(u => u.Email)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.CreatedAt,
                u.LockoutEnd,
                Roles = (from ur in db.UserRoles
                         join r in db.Roles on ur.RoleId equals r.Id
                         where ur.UserId == u.Id
                         orderby r.Name
                         select r.Name).ToList(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(u => new UserDto(
                u.Id,
                u.Email ?? string.Empty,
                u.Roles.OfType<string>().ToList(),
                u.CreatedAt,
                u.LockoutEnd))
            .ToList();

        return new PagedResult<UserDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<SetRolesResult> SetRolesAsync(
        string userId,
        IReadOnlyList<string> roles,
        string actingUserId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return new SetRolesResult(SetRolesOutcome.NotFound, null);
        }

        var current = await userManager.GetRolesAsync(user);
        var removesAdmin = current.Contains(Roles.Admin) && !roles.Contains(Roles.Admin);

        if (removesAdmin)
        {
            // Guards against an application nobody can administer any more.
            if (string.Equals(userId, actingUserId, StringComparison.Ordinal))
            {
                return new SetRolesResult(SetRolesOutcome.CannotRemoveOwnAdmin, await ToDtoAsync(user));
            }

            var admins = await userManager.GetUsersInRoleAsync(Roles.Admin);
            if (admins.Count <= 1)
            {
                return new SetRolesResult(SetRolesOutcome.LastAdmin, await ToDtoAsync(user));
            }
        }

        var toRemove = current.Except(roles, StringComparer.Ordinal).ToList();
        var toAdd = roles.Except(current, StringComparer.Ordinal).ToList();

        if (toRemove.Count > 0)
        {
            EnsureSucceeded(await userManager.RemoveFromRolesAsync(user, toRemove));
        }

        if (toAdd.Count > 0)
        {
            EnsureSucceeded(await userManager.AddToRolesAsync(user, toAdd));
        }

        if (toRemove.Count > 0 || toAdd.Count > 0)
        {
            LogRolesChanged(logger, user.Id, string.Join(",", current), string.Join(",", roles), actingUserId);
        }

        return new SetRolesResult(SetRolesOutcome.Updated, await ToDtoAsync(user));
    }

    private async Task<UserDto> ToDtoAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDto(user.Id, user.Email ?? string.Empty, roles.Order(StringComparer.Ordinal).ToList(), user.CreatedAt, user.LockoutEnd);
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Role change failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Roles of user {UserId} changed from [{OldRoles}] to [{NewRoles}] by {ActingUserId}")]
    private static partial void LogRolesChanged(ILogger logger, string userId, string oldRoles, string newRoles, string actingUserId);
}
