using Emissions.Application.Common;

namespace Emissions.Application.Facilities;

/// <summary>Read-only queries for facilities and their emissions.</summary>
public interface IFacilityQueries
{
    Task<PagedResult<FacilityListItemDto>> SearchAsync(FacilitySearchQuery query, CancellationToken cancellationToken);

    /// <summary>Returns null when the facility does not exist.</summary>
    Task<FacilityDetailsDto?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Returns null when the facility does not exist; an empty list when it has no matching emissions.</summary>
    Task<IReadOnlyList<EmissionPointDto>?> GetEmissionsAsync(int id, FacilityEmissionsQuery query, CancellationToken cancellationToken);
}
