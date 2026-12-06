using System.Data;
using Dapper;
using Emissions.Infrastructure.Persistence.Sql;

namespace Emissions.Infrastructure.Analysis;

/// <summary>Calls the thesis procedure es.usp_RunInference for one year.</summary>
internal sealed class InferenceRunner(SqlConnectionFactory connections)
{
    /// <summary>A full run (all years) takes ~2 minutes, one year ~10 seconds; this leaves plenty of room.</summary>
    private const int CommandTimeoutSeconds = 15 * 60;

    public async Task<InferenceRunResult> RunForYearAsync(int year, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);

        // The procedure ends with SELECT * FROM es.Inference_Run WHERE Run_ID = @Run_ID.
        var command = new CommandDefinition(
            "es.usp_RunInference",
            new { YearFrom = year, YearTo = year },
            commandType: CommandType.StoredProcedure,
            commandTimeout: CommandTimeoutSeconds,
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleAsync<InferenceRunRow>(command);
        return new InferenceRunResult(row.Run_ID, row.CasesCount ?? 0);
    }

    // Column names of es.Inference_Run.
#pragma warning disable CA1707 // Identifiers should not contain underscores: matches the column Run_ID
    private sealed class InferenceRunRow
    {
        public int Run_ID { get; init; }
        public int? CasesCount { get; init; }
    }
#pragma warning restore CA1707
}

internal sealed record InferenceRunResult(int InferenceRunId, int CasesCount);
