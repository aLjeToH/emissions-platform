using Microsoft.AspNetCore.Identity;

namespace Emissions.Infrastructure.Identity;

/// <summary>Application user (ASP.NET Core Identity). The e-mail is also the user name.</summary>
public sealed class AppUser : IdentityUser
{
    public DateTimeOffset CreatedAt { get; set; }
}
