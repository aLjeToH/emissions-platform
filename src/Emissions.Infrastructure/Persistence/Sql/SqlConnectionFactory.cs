using Microsoft.Data.SqlClient;

namespace Emissions.Infrastructure.Persistence.Sql;

/// <summary>
/// Opens connections for Dapper queries (heavy aggregations, stored procedures).
/// Uses the same connection string as the EF Core contexts.
/// </summary>
internal sealed class SqlConnectionFactory(string connectionString)
{
    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
