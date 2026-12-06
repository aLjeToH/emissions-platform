using Emissions.Application.Common;

namespace Emissions.Application.Analysis;

/// <summary>Analysis runs: queue the expert system for a year and follow its status.</summary>
public interface IAnalysisRunService
{
    /// <summary>
    /// Queues a run for the year. Only one run per year can be queued or running at a time
    /// (Run is the existing active run when the outcome is AlreadyActive).
    /// </summary>
    Task<QueueAnalysisResult> QueueAsync(int year, string requestedBy, CancellationToken cancellationToken);

    Task<AnalysisRunDto?> GetAsync(int id, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<PagedResult<AnalysisRunDto>> ListAsync(AnalysisRunListQuery query, CancellationToken cancellationToken);
}
