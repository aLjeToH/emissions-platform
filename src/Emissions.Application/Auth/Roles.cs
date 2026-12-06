namespace Emissions.Application.Auth;

/// <summary>Application roles. A guest is simply an unauthenticated request.</summary>
public static class Roles
{
    /// <summary>Environmental inspector: sees expert-system conclusions and starts analysis runs.</summary>
    public const string Analyst = "Analyst";

    /// <summary>Knowledge-base expert: everything an Analyst can do plus rules, thresholds and user roles.</summary>
    public const string Admin = "Admin";

    /// <summary>Roles allowed to read assessments: for [Authorize(Roles = ...)].</summary>
    public const string AnalystOrAdmin = Analyst + "," + Admin;

    public static IReadOnlyList<string> All { get; } = [Analyst, Admin];
}
