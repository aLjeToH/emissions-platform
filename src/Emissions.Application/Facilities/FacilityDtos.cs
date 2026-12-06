namespace Emissions.Application.Facilities;

/// <summary>A row of the facility search result.</summary>
public sealed record FacilityListItemDto(
    int Id,
    string InspireId,
    string? Name,
    string? City,
    string? CountryCode,
    string? CountryName,
    string SectorCode,
    string ActivityCode,
    string? ActivityName);

/// <summary>Facility card.</summary>
public sealed record FacilityDetailsDto(
    int Id,
    string InspireId,
    string? Name,
    string? ParentCompanyName,
    string? City,
    string? StreetName,
    string? CountryCode,
    string? CountryName,
    double? Latitude,
    double? Longitude,
    string SectorCode,
    string SectorName,
    string ActivityCode,
    string? ActivityName,
    string NaceCode,
    string? NaceName,
    FacilityClusterDto? Cluster);

/// <summary>Behaviour cluster of the facility (k-means, thesis data mining). Null when not clustered.</summary>
public sealed record FacilityClusterDto(string Code, string Name);

/// <summary>
/// Yearly emissions of one pollutant by one facility, in kilograms.
/// Release = to air, water and land; Transfer = off-site transfer with waste water.
/// </summary>
public sealed record EmissionPointDto(
    int Year,
    string PollutantCode,
    string? PollutantName,
    double ReleaseKg,
    double AccidentalReleaseKg,
    double TransferKg);
