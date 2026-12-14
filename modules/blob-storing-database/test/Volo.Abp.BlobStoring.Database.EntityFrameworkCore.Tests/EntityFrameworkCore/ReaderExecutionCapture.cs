using System;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Volo.Abp.BlobStoring.Database.EntityFrameworkCore;

public class ReaderExecutionCapture : DbCommandInterceptor
{
    private static readonly AsyncLocal<ConcurrentQueue<bool>> Executions = new();

    /// <summary>
    /// Records whether each reader is executed asynchronously (true) or synchronously (false).
    /// </summary>
    public static IDisposable Begin(out ConcurrentQueue<bool> executions)
    {
        executions = new ConcurrentQueue<bool>();
        Executions.Value = executions;
        return new DisposeAction(() => Executions.Value = null);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Executions.Value?.Enqueue(false);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Executions.Value?.Enqueue(true);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
