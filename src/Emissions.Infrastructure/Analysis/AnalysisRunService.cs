using Emissions.Application.Analysis;
using Emissions.Application.Common;
using Emissions.Application.References;
using Emissions.Domain.Analysis;
using Emissions.Infrastructure.Persistence.App;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Emissions.Infrastructure.Analysis;

internal sealed partial class AnalysisRunService(
    AppDbContext db,
    AnalysisQueue queue,
    IReferenceDataQueries references,
    TimeProvider timeProvider,
    ILogger<AnalysisRunService> logger) : IAnalysisRunService
{
    // SQL Server error numbers for a duplicate key in a unique index / constraint.
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<QueueAnalysisResult> QueueAsync(int year, string requestedBy, CancellationToken cancellationToken)
    {
        var years = await references.GetYearsAsync(cancellationToken);
        if (!years.Contains(year))
        {
            return new QueueAnalysisResult(QueueAnalysisOutcome.NoDataForYear, null);
        }

        // Fast path: an active run already exists.
        var active = await FindActiveAsync(year, cancellationToken);
        if (active is not null)
        {
            return new QueueAnalysisResult(QueueAnalysisOutcome.AlreadyActive, await ToDtoAsync(active, cancellationToken));
        }

        var run = AnalysisRun.Queue(year, requestedBy, timeProvider.GetUtcNow());
        db.AnalysisRuns.Add(run);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // Race: another request queued the same year between our check and our insert.
            // The filtered unique index UX_AnalysisRuns_Year_Active rejected the second row.
            db.Entry(run).State = EntityState.Detached;
            active = await FindActiveAsync(year, cancellationToken);
            return new QueueAnalysisResult(
                QueueAnalysisOutcome.AlreadyActive,
                active is null ? null : await ToDtoAsync(active, cancellationToken));
        }

        queue.Enqueue(run.Id);
        LogRunQueued(logger, run.Id, year, requestedBy);

        return new QueueAnalysisResult(QueueAnalysisOutcome.Queued, await ToDtoAsync(run, cancellationToken));
    }

    public async Task<AnalysisRunDto?> GetAsync(int id, CancellationToken cancellationToken)
    {
        var run = await db.AnalysisRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        return run is null ? null : await ToDtoAsync(run, cancellationToken);
    }

    public async Task<PagedResult<AnalysisRunDto>> ListAsync(AnalysisRunListQuery query, CancellationToken cancellationToken)
    {
        var total = await db.AnalysisRuns.CountAsync(cancellationToken);
        var runs = await db.AnalysisRuns
            .AsNoTracking()
            .OrderByDescending(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var emails = await GetEmailsAsync(runs.Select(r => r.RequestedBy), cancellationToken);
        var items = runs.Select(r => ToDto(r, emails.GetValueOrDefault(r.RequestedBy))).ToList();
        return new PagedResult<AnalysisRunDto>(items, query.Page, query.PageSize, total);
    }

    /// <summary>E-mails of the given users in one query (one page of runs has only a few distinct users).</summary>
    private async Task<Dictionary<string, string?>> GetEmailsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        return await db.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);
    }

    private async Task<AnalysisRunDto> ToDtoAsync(AnalysisRun run, CancellationToken cancellationToken)
    {
        var emails = await GetEmailsAsync([run.RequestedBy], cancellationToken);
        return ToDto(run, emails.GetValueOrDefault(run.RequestedBy));
    }

    private Task<AnalysisRun?> FindActiveAsync(int year, CancellationToken cancellationToken) =>
        db.AnalysisRuns
            .AsNoTracking()
            .Where(r => r.Year == year && (r.Status == AnalysisRunStatus.Queued || r.Status == AnalysisRunStatus.Running))
            .SingleOrDefaultAsync(cancellationToken);

    internal static AnalysisRunDto ToDto(AnalysisRun run, string? requestedByEmail) => new(
        run.Id,
        run.Year,
        run.Status.ToString(),
        run.RequestedBy,
        requestedByEmail,
        run.CreatedAt,
        run.StartedAt,
        run.FinishedAt,
        run.StartedAt is not null && run.FinishedAt is not null
            ? Math.Round((run.FinishedAt.Value - run.StartedAt.Value).TotalSeconds, 1)
            : null,
        run.ProcessedCount,
        run.InferenceRunId,
        run.Error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analysis run {RunId} for year {Year} queued by {UserId}")]
    private static partial void LogRunQueued(ILogger logger, int runId, int year, string userId);
}
