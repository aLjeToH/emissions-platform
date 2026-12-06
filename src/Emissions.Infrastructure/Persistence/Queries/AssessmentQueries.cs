using Emissions.Application.Assessments;
using Emissions.Application.Common;
using Emissions.Domain.Reference;
using Emissions.Infrastructure.Persistence.Scaffolded;
using Microsoft.EntityFrameworkCore;

namespace Emissions.Infrastructure.Persistence.Queries;

/// <summary>
/// Reads the expert-system working memory (es.Assessment_Case, Assessment_Result, Rule_Firing, Case_Fact).
/// These tables have no foreign keys in the database, so they are joined explicitly.
/// </summary>
internal sealed class AssessmentQueries(EmissionsDwContext db) : IAssessmentQueries
{
    private const string TrendLevelFact = "TREND_LEVEL";
    private const string ContributionLevelFact = "CONTRIB_LEVEL";
    private const string AccidentLevelFact = "ACCIDENT_LEVEL";
    private const string TrendRangeFact = "TREND_RANGE";

    private static readonly string[] LevelFacts = [TrendLevelFact, ContributionLevelFact, AccidentLevelFact, TrendRangeFact];

    public async Task<PagedResult<AssessmentListItemDto>> SearchAsync(AssessmentSearchQuery query, CancellationToken cancellationToken)
    {
        var cases =
            from c in db.AssessmentCase
            join r in db.AssessmentResult on c.CaseId equals r.CaseId
            select new { c, r };

        if (query.Year is not null)
        {
            cases = cases.Where(x => x.c.Year == query.Year);
        }

        if (query.FacilityId is not null)
        {
            cases = cases.Where(x => x.c.FacilitySk == query.FacilityId);
        }

        if (query.Priority is not null)
        {
            cases = cases.Where(x => x.r.FinalPriorityRank == query.Priority);
        }

        if (!string.IsNullOrWhiteSpace(query.Country))
        {
            cases = cases.Where(x => x.c.CountryCode == query.Country);
        }

        if (!string.IsNullOrWhiteSpace(query.Sector))
        {
            cases = cases.Where(x => x.c.SectorCode == query.Sector);
        }

        if (!string.IsNullOrWhiteSpace(query.Pollutant))
        {
            cases = cases.Where(x => x.c.PollutantCode == query.Pollutant);
        }

        var totalCount = await cases.CountAsync(cancellationToken);

        var rows = await (
                from x in cases
                join f in db.DimFacility on x.c.FacilitySk equals f.FacilitySk
                orderby x.r.FinalPriorityRank descending, x.c.ReleaseKg descending, x.c.CaseId
                select new
                {
                    x.c.FacilitySk,
                    f.FacilityName,
                    x.c.CountryCode,
                    x.c.SectorCode,
                    x.c.PollutantCode,
                    x.c.Year,
                    x.c.ReleaseKg,
                    x.c.TrendIndex,
                    x.c.ContributionShare,
                    x.c.AccidentalShare,
                    x.r.FinalPriorityRank,
                    x.r.DataCheckRequired,
                    x.r.ForecastClass,
                    x.r.ForecastProbability,
                    x.r.RulesFired,
                })
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var priorities = await LoadPrioritiesAsync(cancellationToken);

        var items = rows
            .Select(r => new AssessmentListItemDto(
                r.FacilitySk,
                r.FacilityName,
                r.CountryCode,
                r.CountryCode is null ? null : Countries.GetName(r.CountryCode),
                r.SectorCode,
                r.PollutantCode,
                r.Year,
                r.ReleaseKg,
                r.TrendIndex,
                r.ContributionShare,
                r.AccidentalShare,
                priorities[r.FinalPriorityRank],
                r.DataCheckRequired,
                r.ForecastClass,
                r.ForecastProbability,
                r.RulesFired))
            .ToList();

        return new PagedResult<AssessmentListItemDto>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<AssessmentSummaryDto> GetSummaryAsync(AssessmentSummaryQuery query, CancellationToken cancellationToken)
    {
        var cases =
            from c in db.AssessmentCase
            join r in db.AssessmentResult on c.CaseId equals r.CaseId
            where c.Year == query.Year
            select new { c.CountryCode, r.FinalPriorityRank };

        if (!string.IsNullOrWhiteSpace(query.Country))
        {
            cases = cases.Where(x => x.CountryCode == query.Country);
        }

        var counts = await cases
            .GroupBy(x => x.FinalPriorityRank)
            .Select(g => new { Rank = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Rank, x => x.Count, cancellationToken);

        var priorities = await LoadPrioritiesAsync(cancellationToken);

        // All five levels, so the dashboard does not have to fill the gaps.
        var byPriority = priorities.Values
            .OrderByDescending(p => p.Rank)
            .Select(p => new PriorityCountDto(p, counts.GetValueOrDefault(p.Rank)))
            .ToList();

        return new AssessmentSummaryDto(query.Year!.Value, query.Country, counts.Values.Sum(), byPriority);
    }

    public async Task<AssessmentDetailsDto?> GetAsync(int facilityId, string pollutantCode, int year, CancellationToken cancellationToken)
    {
        // Unique key in the database: (Facility_SK, Pollutant_SK, Year); PollutantCode is stored in the case too.
        var row = await (
                from ac in db.AssessmentCase
                join ar in db.AssessmentResult on ac.CaseId equals ar.CaseId
                join f in db.DimFacility on ac.FacilitySk equals f.FacilitySk
                where ac.FacilitySk == facilityId && ac.PollutantCode == pollutantCode && ac.Year == year
                select new { Case = ac, Result = ar, f.FacilityName })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var c = row.Case;
        var r = row.Result;

        var levels = await db.CaseFact
            .Where(f => f.CaseId == c.CaseId && LevelFacts.Contains(f.FactCode))
            .ToDictionaryAsync(f => f.FactCode, f => f.FactValue, cancellationToken);

        // Every rule that matched, not only the selected ones: shows how conflicts were resolved.
        var rules = await (
                from rf in db.RuleFiring
                join rule in db.Rule on rf.RuleId equals rule.RuleId
                where rf.CaseId == c.CaseId
                orderby rf.IsSelected descending, rule.RuleType, rule.RuleCode
                select new FiredRuleDto(
                    rule.RuleCode,
                    rule.RuleType,
                    rule.Category,
                    rule.KnowledgeSource,
                    rule.DescriptionUa,
                    rule.Confidence,
                    rf.IsSelected))
            .ToListAsync(cancellationToken);

        var priorities = await LoadPrioritiesAsync(cancellationToken);

        return new AssessmentDetailsDto(
            c.FacilitySk,
            row.FacilityName,
            c.CountryCode,
            c.CountryCode is null ? null : Countries.GetName(c.CountryCode),
            c.SectorCode,
            c.ActivityCode,
            c.PollutantCode,
            c.Year,
            c.Year + 1,
            new AssessmentKpiDto(
                c.ReleaseKg,
                c.AccidentalKg,
                c.Baseline3YKg,
                c.TrendIndex,
                c.AccidentalShare,
                c.ContributionShare,
                c.GroupFacilities),
            new AssessmentLevelsDto(
                levels.GetValueOrDefault(TrendLevelFact),
                levels.GetValueOrDefault(ContributionLevelFact),
                levels.GetValueOrDefault(AccidentLevelFact),
                levels.GetValueOrDefault(TrendRangeFact)),
            new AssessmentFeaturesDto(c.SizeClass, c.MethodType, c.HistoryBand, c.GroupBand, c.ClusterCode),
            r.BasePriorityRank,
            r.PriorityShift,
            priorities[r.FinalPriorityRank],
            r.DataCheckRequired,
            r.ForecastClass,
            r.ForecastProbability,
            r.RecommendationUa,
            r.ExplanationUa,
            rules,
            c.RunId);
    }

    /// <summary>The five priority levels (a tiny table; cached together with other references in stage 3).</summary>
    private async Task<Dictionary<int, PriorityDto>> LoadPrioritiesAsync(CancellationToken cancellationToken) =>
        await db.PriorityLevel
            .ToDictionaryAsync(
                p => p.PriorityRank,
                p => new PriorityDto(p.PriorityRank, p.PriorityCode, p.PriorityNameUa, p.Color),
                cancellationToken);
}
