using Emissions.Application.References;
using Emissions.Domain.Reference;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.Queries;

internal sealed class ReferenceDataQueries(EmissionsDwContext db) : IReferenceDataQueries
{
    /// <summary>Code of the "unknown" member of Dim_Activity (Activity_SK = -1).</summary>
    private const string UnknownSectorCode = "N/A";

    public async Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.DimFacility
            .Where(f => f.SiteSkNavigation.CountryCode != null)
            .GroupBy(f => f.SiteSkNavigation.CountryCode!)
            .Select(g => new { Code = g.Key, FacilityCount = g.Count() })
            .ToListAsync(cancellationToken);

        // Names come from the in-code reference, so they are added after the query.
        return rows
            .Select(r => new CountryDto(r.Code, Countries.GetName(r.Code), r.FacilityCount))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<SectorDto>> GetSectorsAsync(CancellationToken cancellationToken) =>
        await db.DimActivity
            .Where(a => a.SectorCode != UnknownSectorCode)
            .Select(a => new { a.SectorCode, a.SectorName })
            .Distinct()
            .OrderBy(a => a.SectorCode)
            .Select(a => new SectorDto(a.SectorCode, a.SectorName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PollutantDto>> GetPollutantsAsync(CancellationToken cancellationToken) =>
        await db.DimPollutant
            .OrderBy(p => p.PollutantCode)
            .Select(p => new PollutantDto(p.PollutantCode, p.PollutantName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<int>> GetYearsAsync(CancellationToken cancellationToken) =>
        await db.FactPollutantReleases
            .Select(f => f.DateSkNavigation.Year)
            .Distinct()
            .OrderBy(year => year)
            .ToListAsync(cancellationToken);
}
