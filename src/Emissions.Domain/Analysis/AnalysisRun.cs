namespace Emissions.Domain.Analysis;

/// <summary>
/// One request to run the expert system (es.usp_RunInference) for a year.
/// State changes only through the methods below, so an impossible transition
/// (e.g. Completed → Running) is a bug that fails loudly instead of corrupting the history.
/// </summary>
public sealed class AnalysisRun
{
    public const int MaxErrorLength = 2000;

    // For EF Core materialization.
    private AnalysisRun()
    {
        RequestedBy = string.Empty;
    }

    private AnalysisRun(int year, string requestedBy, DateTimeOffset now)
    {
        Year = year;
        RequestedBy = requestedBy;
        Status = AnalysisRunStatus.Queued;
        CreatedAt = now;
    }

    public int Id { get; private set; }

    public int Year { get; private set; }

    public AnalysisRunStatus Status { get; private set; }

    /// <summary>Id of the user who requested the run.</summary>
    public string RequestedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Number of assessed cases (facility × pollutant) for the year.</summary>
    public int? ProcessedCount { get; private set; }

    /// <summary>Run_ID in es.Inference_Run (the thesis run log), set when the procedure finished.</summary>
    public int? InferenceRunId { get; private set; }

    public string? Error { get; private set; }

    public bool IsActive => Status is AnalysisRunStatus.Queued or AnalysisRunStatus.Running;

    public static AnalysisRun Queue(int year, string requestedBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedBy);
        return new AnalysisRun(year, requestedBy, now);
    }

    public void Start(DateTimeOffset now)
    {
        EnsureStatus(AnalysisRunStatus.Queued, nameof(Start));
        Status = AnalysisRunStatus.Running;
        StartedAt = now;
    }

    public void Complete(DateTimeOffset now, int processedCount, int? inferenceRunId)
    {
        EnsureStatus(AnalysisRunStatus.Running, nameof(Complete));
        Status = AnalysisRunStatus.Completed;
        FinishedAt = now;
        ProcessedCount = processedCount;
        InferenceRunId = inferenceRunId;
    }

    /// <summary>A run can fail while queued (e.g. the API stopped) or while running.</summary>
    public void Fail(DateTimeOffset now, string error)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException($"Cannot fail analysis run {Id} in status {Status}.");
        }

        Status = AnalysisRunStatus.Failed;
        FinishedAt = now;
        Error = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
    }

    private void EnsureStatus(AnalysisRunStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException($"Cannot {action.ToLowerInvariant()} analysis run {Id} in status {Status}.");
        }
    }
}
