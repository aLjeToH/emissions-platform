using System.Reflection;

namespace Emissions.UnitTests.Architecture;

/// <summary>
/// Guards the Clean Architecture rule: dependencies point inwards only
/// (Api -> Application -> Domain; Infrastructure implements Application).
/// </summary>
public class LayerDependencyTests
{
    private static readonly Assembly Domain = typeof(global::Emissions.Domain.AssemblyReference).Assembly;
    private static readonly Assembly Application = typeof(global::Emissions.Application.AssemblyReference).Assembly;
    private static readonly Assembly Infrastructure = typeof(global::Emissions.Infrastructure.AssemblyReference).Assembly;

    [Fact]
    public void Domain_does_not_reference_other_layers_or_frameworks()
    {
        var forbidden = new[]
        {
            "Emissions.Application",
            "Emissions.Infrastructure",
            "Emissions.Api",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
        };

        Assert.DoesNotContain(ReferencedNames(Domain), name => forbidden.Any(name.StartsWith));
    }

    [Fact]
    public void Application_does_not_reference_Infrastructure_or_Api()
    {
        var forbidden = new[] { "Emissions.Infrastructure", "Emissions.Api" };

        Assert.DoesNotContain(ReferencedNames(Application), name => forbidden.Any(name.StartsWith));
    }

    [Fact]
    public void Infrastructure_does_not_reference_Api()
    {
        Assert.DoesNotContain("Emissions.Api", ReferencedNames(Infrastructure));
    }

    private static IEnumerable<string> ReferencedNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty);
}
