namespace Emissions.Domain.Analysis;

/// <summary>Lifecycle of an analysis run: Queued → Running → Completed | Failed.</summary>
public enum AnalysisRunStatus
{
    Queued,
    Running,
    Completed,
    Failed,
}
