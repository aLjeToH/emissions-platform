namespace Emissions.Application.Common;

/// <summary>One page of a list plus the total number of items that match the filters.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
