using System.Threading.Channels;

namespace Emissions.Infrastructure.Analysis;

/// <summary>
/// In-memory queue of analysis run ids. The run itself is stored in app.AnalysisRuns first,
/// so the queue only says "there is work"; after a restart, unfinished runs are marked as failed.
/// One reader (AnalysisRunWorker) means one run at a time.
/// </summary>
internal sealed class AnalysisQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public void Enqueue(int runId)
    {
        // Unbounded channel: TryWrite only fails after the channel is completed (shutdown).
        if (!_channel.Writer.TryWrite(runId))
        {
            throw new InvalidOperationException("The analysis queue is closed.");
        }
    }

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
