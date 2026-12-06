using Emissions.Application.Common;
using Emissions.Application.Facilities;
using Emissions.Domain.Reference;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Emissions.Infrastructure.Persistence.Scaffolded.Entities;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.Queries;

internal sealed class FacilityQueries(EmissionsDwContext db) : IFacilityQueries
{
    private const string ReleaseFlow = "Release";
    private const string TransferFlow = "Transfer";

    public async Task<PagedResult<FacilityListItemDto>> SearchAsync(FacilitySearchQuery query, CancellationToken cancellationToken)
    {
        var facilities = db.DimFacility.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            facilities = facilities.Where(f =>
                (f.FacilityName != null && f.FacilityName.Contains(search)) ||
                f.FacilityInspireId.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Country))
        {
            facilities = facilities.Where(f => f.SiteSkNavigation.CountryCode == query.Country);
        }

        if (!string.IsNullOrWhiteSpace(query.Sector))
        {
            facilities = facilities.Where(f => f.ActivitySkNavigation.SectorCode == query.Sector);
        }

        if (!string.IsNullOrWhiteSpace(query.Pollutant))
        {
            facilities = facilities.Where(f =>
                f.FactPollutantReleases.Any(r => r.PollutantSkNavigation.PollutantCode == query.Pollutant));
        }

        var totalCount = await facilities.CountAsync(cancellationToken);

        var rows = await ApplySort(facilities, query.Sort)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(f => new
            {
                f.FacilitySk,
                f.FacilityInspireId,
                f.FacilityName,
                f.City,
                f.SiteSkNavigation.CountryCode,
                f.ActivitySkNavigation.SectorCode,
                f.ActivitySkNavigation.ActivityCode,
                f.ActivitySkNavigation.ActivityName,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new FacilityListItemDto(
                r.FacilitySk,
                r.FacilityInspireId,
                r.FacilityName,
                r.City,
                r.CountryCode,
                r.CountryCode is null ? null : Countries.GetName(r.CountryCode),
                r.SectorCode,
                r.ActivityCode,
                r.ActivityName))
            .ToList();

        return new PagedResult<FacilityListItemDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<FacilityDetailsDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var row = await db.DimFacility
            .Where(f => f.FacilitySk == id)
            .Select(f => new
            {
                f.FacilitySk,
                f.FacilityInspireId,
                f.FacilityName,
                f.ParentCompanyName,
                f.City,
                f.StreetName,
                f.SiteSkNavigation.CountryCode,
                f.SiteSkNavigation.CoordinatesLat,
                f.SiteSkNavigation.CoordinatesLon,
                f.ActivitySkNavigation.SectorCode,
                f.ActivitySkNavigation.SectorName,
                f.ActivitySkNavigation.ActivityCode,
                f.ActivitySkNavigation.ActivityName,
                f.EconomicActivitySkNavigation.EconomicActivityCode,
                f.EconomicActivitySkNavigation.EconomicActivityName,
                // dm.FacilityCluster has no foreign key in the database, so it is joined explicitly.
                ClusterCode = db.FacilityCluster
                    .Where(c => c.FacilitySk == f.FacilitySk)
                    .Select(c => c.ClusterCode)
                    .FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new FacilityDetailsDto(
            row.FacilitySk,
            row.FacilityInspireId,
            row.FacilityName,
            row.ParentCompanyName,
            row.City,
            row.StreetName,
            row.CountryCode,
            row.CountryCode is null ? null : Countries.GetName(row.CountryCode),
            row.CoordinatesLat,
            row.CoordinatesLon,
            row.SectorCode,
            row.SectorName,
            row.ActivityCode,
            row.ActivityName,
            row.EconomicActivityCode,
            row.EconomicActivityName,
            row.ClusterCode is null ? null : new FacilityClusterDto(row.ClusterCode, FacilityClusters.GetName(row.ClusterCode)));
    }

    public async Task<IReadOnlyList<EmissionPointDto>?> GetEmissionsAsync(
        int id,
        FacilityEmissionsQuery query,
        CancellationToken cancellationToken)
    {
        if (!await db.DimFacility.AnyAsync(f => f.FacilitySk == id, cancellationToken))
        {
            return null;
        }

        var facts = db.FactPollutantReleases.Where(f => f.FacilitySk == id);

        if (!string.IsNullOrWhiteSpace(query.Pollutant))
        {
            facts = facts.Where(f => f.PollutantSkNavigation.PollutantCode == query.Pollutant);
        }

        if (query.From is not null)
        {
            facts = facts.Where(f => f.DateSkNavigation.Year >= query.From);
        }

        if (query.To is not null)
        {
            facts = facts.Where(f => f.DateSkNavigation.Year <= query.To);
        }

        // One fact row = facility x year x pollutant x medium x method.
        // Sum per year and pollutant, splitting releases (air, water, land) from waste-water transfers.
        return await facts
            .Select(f => new
            {
                f.DateSkNavigation.Year,
                f.PollutantSkNavigation.PollutantCode,
                f.PollutantSkNavigation.PollutantName,
                Release = f.MediumSkNavigation.FlowType == ReleaseFlow ? f.QuantityKg ?? 0 : 0,
                Accidental = f.MediumSkNavigation.FlowType == ReleaseFlow ? f.AccidentalQuantityKg ?? 0 : 0,
                Transfer = f.MediumSkNavigation.FlowType == TransferFlow ? f.QuantityKg ?? 0 : 0,
            })
            .GroupBy(x => new { x.Year, x.PollutantCode, x.PollutantName })
            .OrderBy(g => g.Key.PollutantCode)
            .ThenBy(g => g.Key.Year)
            .Select(g => new EmissionPointDto(
                g.Key.Year,
                g.Key.PollutantCode,
                g.Key.PollutantName,
                g.Sum(x => x.Release),
                g.Sum(x => x.Accidental),
                g.Sum(x => x.Transfer)))
            .ToListAsync(cancellationToken);
    }

    private static IOrderedQueryable<DimFacility> ApplySort(IQueryable<DimFacility> facilities, string sort) =>
        sort switch
        {
            "-name" => NamelessLast(facilities).ThenByDescending(f => f.FacilityName).ThenBy(f => f.FacilitySk),
            "country" => facilities.OrderBy(f => f.SiteSkNavigation.CountryCode).ThenBy(f => f.FacilityName).ThenBy(f => f.FacilitySk),
            "-country" => facilities.OrderByDescending(f => f.SiteSkNavigation.CountryCode).ThenBy(f => f.FacilityName).ThenBy(f => f.FacilitySk),
            "id" => facilities.OrderBy(f => f.FacilitySk),
            "-id" => facilities.OrderByDescending(f => f.FacilitySk),
            // "name" (the default; other values are rejected by validation)
            _ => NamelessLast(facilities).ThenBy(f => f.FacilityName).ThenBy(f => f.FacilitySk),
        };

    /// <summary>
    /// Some EEA records have an empty facility name (147 in the thesis data);
    /// they go to the end of a name-sorted list in both directions.
    /// </summary>
    private static IOrderedQueryable<DimFacility> NamelessLast(IQueryable<DimFacility> facilities) =>
        facilities.OrderBy(f => f.FacilityName == null || f.FacilityName.Trim() == string.Empty ? 1 : 0);
}
