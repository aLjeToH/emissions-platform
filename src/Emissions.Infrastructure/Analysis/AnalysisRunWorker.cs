using Emissions.Domain.Analysis;
using Emissions.Infrastructure.Caching;
using Emissions.Infrastructure.Persistence.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Emissions.Infrastructure.Analysis;

/// <summary>
/// Executes queued analysis runs one at a time: Queued → Running → Completed | Failed.
/// The procedure itself also refuses parallel runs (sp_getapplock), so even a second API instance
/// cannot run two at once; its error would simply mark the run as failed.
/// </summary>
internal sealed partial class AnalysisRunWorker(
    AnalysisQueue queue,
    IServiceScopeFactory scopeFactory,
    YearCacheInvalidator cacheInvalidator,
    TimeProvider timeProvider,
    ILogger<AnalysisRunWorker> logger) : BackgroundService
{
    private const string RestartMessage = "The API was restarted before the run finished. Start the analysis again.";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await FailOrphanedRunsAsync(stoppingToken);

        await foreach (var runId in queue.ReadAllAsync(stoppingToken))
        {
            await ProcessAsync(runId, stoppingToken);
        }
    }

    /// <summary>
    /// The queue lives in memory: runs that were queued or running when the API stopped will never be picked up.
    /// Mark them as failed, so they do not block the year (filtered unique index) and the history is honest.
    /// </summary>
    private async Task FailOrphanedRunsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var orphaned = await db.AnalysisRuns
                .Where(r => r.Status == AnalysisRunStatus.Queued || r.Status == AnalysisRunStatus.Running)
                .ToListAsync(cancellationToken);

            if (orphaned.Count == 0)
            {
                return;
            }

            var now = timeProvider.GetUtcNow();
            foreach (var run in orphaned)
            {
                run.Fail(now, RestartMessage);
            }

            await db.SaveChangesAsync(cancellationToken);
            LogOrphanedRunsFailed(logger, orphaned.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // E.g. migrations not applied yet: the worker still starts, the API stays up.
            LogOrphanCheckFailed(logger, ex);
        }
    }

    private async Task ProcessAsync(int runId, CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var runner = scope.ServiceProvider.GetRequiredService<InferenceRunner>();

        var run = await db.AnalysisRuns.SingleOrDefaultAsync(r => r.Id == runId, stoppingToken);
        if (run is null || run.Status != AnalysisRunStatus.Queued)
        {
            return;
        }

        run.Start(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(stoppingToken);
        LogRunStarted(logger, run.Id, run.Year);

        try
        {
            var result = await runner.RunForYearAsync(run.Year, stoppingToken);
            run.Complete(timeProvider.GetUtcNow(), result.CasesCount, result.InferenceRunId);
            LogRunCompleted(logger, run.Id, run.Year, result.CasesCount, result.InferenceRunId);

            // New conclusions for the year: cached statistics and summaries of that year are outdated.
            cacheInvalidator.Invalidate(run.Year);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown: the procedure's transaction is rolled back, previous results stay.
            run.Fail(timeProvider.GetUtcNow(), "Cancelled because the API was shutting down.");
        }
        catch (Exception ex)
        {
            // Includes the procedure's own errors, e.g. 50002 "Another inference run is already in progress."
            run.Fail(timeProvider.GetUtcNow(), ex.Message);
            LogRunFailed(logger, ex, run.Id, run.Year);
        }

        // Save the final status even during shutdown.
        await db.SaveChangesAsync(CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Analysis run {RunId} for year {Year} started")]
    private static partial void LogRunStarted(ILogger logger, int runId, int year);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analysis run {RunId} for year {Year} completed: {Cases} cases, es.Inference_Run {InferenceRunId}")]
    private static partial void LogRunCompleted(ILogger logger, int runId, int year, int cases, int inferenceRunId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Analysis run {RunId} for year {Year} failed")]
    private static partial void LogRunFailed(ILogger logger, Exception exception, int runId, int year);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} unfinished analysis runs from a previous start marked as failed")]
    private static partial void LogOrphanedRunsFailed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check for unfinished analysis runs")]
    private static partial void LogOrphanCheckFailed(ILogger logger, Exception exception);
}
