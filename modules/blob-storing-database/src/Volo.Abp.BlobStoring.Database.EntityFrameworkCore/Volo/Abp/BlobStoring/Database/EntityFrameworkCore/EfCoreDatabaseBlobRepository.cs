using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace Volo.Abp.BlobStoring.Database.EntityFrameworkCore;

public class EfCoreDatabaseBlobRepository : EfCoreRepository<IBlobStoringDbContext, DatabaseBlob, Guid>,
    IDatabaseBlobRepository
{
    public EfCoreDatabaseBlobRepository(IDbContextProvider<IBlobStoringDbContext> dbContextProvider)
        : base(dbContextProvider)
    {
    }

    public virtual async Task<DatabaseBlob> FindAsync(
        Guid containerId,
        string name,
        CancellationToken cancellationToken = default)
    {
        // SqlClient reads large binary columns very slowly in async mode, so SQL Server keeps the synchronous query.
        // See https://github.com/dotnet/SqlClient/issues/593
        // Other providers read asynchronously: a synchronous query blocks a thread pool thread while it waits for
        // a free connection, which can starve the thread pool when the connection pool is exhausted.
        var dbContext = await GetDbContextAsync();
        if (EfCoreDatabaseProviderHelper.GetDatabaseProviderOrNull(dbContext.Database.ProviderName) == EfCoreDatabaseProvider.SqlServer)
        {
            return (await GetDbSetAsync())
                .FirstOrDefault(
                x => x.ContainerId == containerId && x.Name == name
            );
        }

        return await (await GetDbSetAsync())
            .FirstOrDefaultAsync(
                x => x.ContainerId == containerId && x.Name == name,
                GetCancellationToken(cancellationToken)
            );
    }

    public virtual async Task<bool> ExistsAsync(
        Guid containerId,
        string name,
        CancellationToken cancellationToken = default)
    {
        return await (await GetDbSetAsync())
            .AnyAsync(
                x => x.ContainerId == containerId && x.Name == name,
                GetCancellationToken(cancellationToken)
            );
    }

    public virtual async Task<bool> DeleteAsync(
        Guid containerId,
        string name,
        bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        //TODO: Should extract this logic to out of the repository and remove this method completely

        var blob = await FindAsync(containerId, name, cancellationToken);
        if (blob == null)
        {
            return false;
        }

        await base.DeleteAsync(blob, autoSave, cancellationToken: GetCancellationToken(cancellationToken));
        return true;
    }
}
