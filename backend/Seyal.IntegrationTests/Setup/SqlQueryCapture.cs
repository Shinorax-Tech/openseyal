using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Seyal.IntegrationTests.Setup;

internal sealed class SqlQueryCapture : DbCommandInterceptor
{
    public List<string> Queries { get; } = [];

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Queries.Add(command.CommandText);

        return ValueTask.FromResult(result);
    }
}