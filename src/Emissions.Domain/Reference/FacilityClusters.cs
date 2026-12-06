using System.Collections.Frozen;

namespace Emissions.Domain.Reference;

/// <summary>
/// English names of the k-means facility clusters K1..K7 from the thesis
/// (dm.ClusterProfile keeps only Ukrainian names).
/// </summary>
public static class FacilityClusters
{
    private static readonly FrozenDictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["K1"] = "Multi-pollutant sources with instrumental monitoring",
        ["K2"] = "Large sources with calculated emissions",
        ["K3"] = "Small stable sources",
        ["K4"] = "Sources with frequently increasing emissions",
        ["K5"] = "Sources with frequently decreasing emissions",
        ["K6"] = "Dominant sources of their sector",
        ["K7"] = "Facilities with systematic accidental releases",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the English cluster name, or the code itself when the code is unknown.</summary>
    public static string GetName(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return Names.TryGetValue(code, out var name) ? name : code;
    }
}
