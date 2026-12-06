using Emissions.Domain.Reference;

namespace Emissions.UnitTests.Domain;

public class ReferenceNamesTests
{
    [Theory]
    [InlineData("DE", "Germany")]
    [InlineData("GB", "United Kingdom")]
    [InlineData("de", "Germany")]
    public void Country_name_is_found_by_code_ignoring_case(string code, string expected)
    {
        Assert.Equal(expected, Countries.GetName(code));
    }

    [Fact]
    public void Unknown_country_code_is_returned_as_is()
    {
        Assert.Equal("XX", Countries.GetName("XX"));
    }

    [Fact]
    public void Cluster_name_is_found_by_code()
    {
        Assert.Equal("Facilities with systematic accidental releases", FacilityClusters.GetName("K7"));
    }

    [Fact]
    public void Unknown_cluster_code_is_returned_as_is()
    {
        Assert.Equal("K9", FacilityClusters.GetName("K9"));
    }
}
