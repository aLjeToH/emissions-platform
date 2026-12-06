using Emissions.Domain.Analysis;

namespace Emissions.UnitTests.Domain;

public class AnalysisRunTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void New_run_is_queued_and_active()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);

        Assert.Equal(AnalysisRunStatus.Queued, run.Status);
        Assert.True(run.IsActive);
        Assert.Equal(2022, run.Year);
        Assert.Equal(T0, run.CreatedAt);
        Assert.Null(run.StartedAt);
    }

    [Fact]
    public void Happy_path_queued_running_completed()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);

        run.Start(T0.AddSeconds(1));
        Assert.Equal(AnalysisRunStatus.Running, run.Status);
        Assert.True(run.IsActive);

        run.Complete(T0.AddSeconds(9), processedCount: 24250, inferenceRunId: 17);
        Assert.Equal(AnalysisRunStatus.Completed, run.Status);
        Assert.False(run.IsActive);
        Assert.Equal(24250, run.ProcessedCount);
        Assert.Equal(17, run.InferenceRunId);
        Assert.Equal(T0.AddSeconds(9), run.FinishedAt);
    }

    [Fact]
    public void Running_run_can_fail_with_error()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);
        run.Start(T0);

        run.Fail(T0.AddSeconds(5), "Another inference run is already in progress.");

        Assert.Equal(AnalysisRunStatus.Failed, run.Status);
        Assert.False(run.IsActive);
        Assert.Equal("Another inference run is already in progress.", run.Error);
    }

    [Fact]
    public void Queued_run_can_fail_without_starting()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);

        run.Fail(T0, "API stopped before the run started.");

        Assert.Equal(AnalysisRunStatus.Failed, run.Status);
        Assert.Null(run.StartedAt);
    }

    [Fact]
    public void Long_error_is_truncated()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);

        run.Fail(T0, new string('x', AnalysisRun.MaxErrorLength + 500));

        Assert.Equal(AnalysisRun.MaxErrorLength, run.Error!.Length);
    }

    [Fact]
    public void Cannot_complete_a_queued_run()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);

        Assert.Throws<InvalidOperationException>(() => run.Complete(T0, 1, null));
    }

    [Fact]
    public void Cannot_start_twice()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);
        run.Start(T0);

        Assert.Throws<InvalidOperationException>(() => run.Start(T0));
    }

    [Fact]
    public void Finished_run_cannot_fail_again()
    {
        var run = AnalysisRun.Queue(2022, "user-1", T0);
        run.Start(T0);
        run.Complete(T0, 1, 1);

        Assert.Throws<InvalidOperationException>(() => run.Fail(T0, "late error"));
    }

    [Fact]
    public void Requested_by_is_required()
    {
        Assert.Throws<ArgumentException>(() => AnalysisRun.Queue(2022, " ", T0));
    }
}
