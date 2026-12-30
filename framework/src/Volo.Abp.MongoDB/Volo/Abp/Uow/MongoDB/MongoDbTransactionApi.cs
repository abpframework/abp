using System.Threading;
using System.Threading.Tasks;
using MongoDB.Driver;
using Volo.Abp.Threading;

namespace Volo.Abp.Uow.MongoDB;

public class MongoDbTransactionApi : ITransactionApi, ISupportsRollback
{
    public IClientSessionHandle SessionHandle { get; }

    protected ICancellationTokenProvider CancellationTokenProvider { get; }

    public MongoDbTransactionApi(
        IClientSessionHandle sessionHandle,
        ICancellationTokenProvider cancellationTokenProvider)
    {
        SessionHandle = sessionHandle;
        CancellationTokenProvider = cancellationTokenProvider;
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await SessionHandle.CommitTransactionAsync(CancellationTokenProvider.FallbackToProvider(cancellationToken));
    }

    public void Dispose()
    {
        SessionHandle.Dispose();
    }

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        // Don't fall back to the ambient token, a rollback should still run when the current operation is canceled.
        await SessionHandle.AbortTransactionAsync(cancellationToken);
    }
}
