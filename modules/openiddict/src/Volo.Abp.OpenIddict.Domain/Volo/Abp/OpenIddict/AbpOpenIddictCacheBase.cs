using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Entities;

namespace Volo.Abp.OpenIddict;

public class AbpOpenIddictCacheBase<TEntity, TModel, TStore>
    where TModel : class
    where TEntity : class
{
    public ILogger<AbpOpenIddictCacheBase<TEntity, TModel, TStore>> Logger { get; set; }

    protected IDistributedCache<TModel> Cache { get; }

    protected IDistributedCache<TModel[]> ArrayCache { get; }

    protected TStore Store { get; }

    protected AbpOpenIddictCacheBase(IDistributedCache<TModel> cache, IDistributedCache<TModel[]> arrayCache, TStore store)
    {
        Cache = cache;
        ArrayCache = arrayCache;
        Store = store;

        Logger = NullLogger<AbpOpenIddictCacheBase<TEntity, TModel, TStore>>.Instance;
    }

    protected virtual async Task<TModel> GetOrAddAsync(string key, Func<Task<TModel>> factory, CancellationToken token = default)
    {
        var model = await Cache.GetOrAddAsync(key, factory, token: token);
        if (model == null || !HasNoConcurrencyStamp(model))
        {
            return model;
        }

        // Read the store directly, an instance running an older version can cache the entry again meanwhile.
        await Cache.RemoveAsync(key, token: token);
        return await factory();
    }

    protected virtual async Task<TModel[]> GetOrAddArrayAsync(string key, Func<Task<TModel[]>> factory, CancellationToken token = default)
    {
        var models = await ArrayCache.GetOrAddAsync(key, factory, token: token);
        if (models == null || !models.Any(HasNoConcurrencyStamp))
        {
            return models;
        }

        await ArrayCache.RemoveAsync(key, token: token);
        return await factory();
    }

    /// <summary>
    /// Entries cached by an older version have no concurrency stamp, so the store can't detect a concurrent update of them.
    /// </summary>
    protected virtual bool HasNoConcurrencyStamp(TModel model)
    {
        return model is IHasConcurrencyStamp hasConcurrencyStamp && hasConcurrencyStamp.ConcurrencyStamp.IsNullOrEmpty();
    }
}
