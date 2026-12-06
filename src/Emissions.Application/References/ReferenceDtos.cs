namespace Emissions.Application.References;

/// <summary>A country that has reporting facilities.</summary>
public sealed record CountryDto(string Code, string Name, int FacilityCount);

/// <summary>E-PRTR Annex I sector (1..9).</summary>
public sealed record SectorDto(string Code, string Name);

/// <summary>A pollutant reported in the data.</summary>
public sealed record PollutantDto(string Code, string? Name);
