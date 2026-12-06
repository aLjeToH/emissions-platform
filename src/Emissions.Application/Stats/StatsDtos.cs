namespace Emissions.Application.Stats;

// All quantities are releases to air, water and land in kilograms
// (waste-water transfers are excluded, as in the expert system).

public sealed record TopEmitterDto(
    int Rank,
    int FacilityId,
    string? FacilityName,
    string? CountryCode,
    string? CountryName,
    string SectorCode,
    double ReleaseKg);

public sealed record SectorShareDto(string SectorCode, string SectorName, double ReleaseKg, double SharePercent);

public sealed record CountryTrendPointDto(int Year, double ReleaseKg, int FacilityCount);

public sealed record MapPointDto(
    int FacilityId,
    string? FacilityName,
    string? CountryCode,
    double Latitude,
    double Longitude,
    double ReleaseKg);
