using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace Volo.Abp.Caching;

/// <summary>
/// Represents a distributed cache of <typeparamref name="TCacheItem" /> type.
/// </summary>
/// <typeparam name="TCacheItem">The type of cache item being cached.</typeparam>
public class DistributedCache<TCacheItem> :
    IDistributedCache<TCacheItem>
    where TCacheItem : class
{
    public IDistributedCache<TCacheItem, string> InternalCache { get; }

    public DistributedCache(IDistributedCache<TCacheItem, string> internalCache)
    {
        InternalCache = internalCache;
    }

    public TCacheItem? Get(string key, bool? hideErrors = null, bool considerUow = false)
    {
        return InternalCache.Get(key, hideErrors, considerUow);
    }

    public KeyValuePair<string, TCacheItem?>[] GetMany(IEnumerable<string> keys, bool? hideErrors = null, bool considerUow = false)
    {
        return InternalCache.GetMany(keys, hideErrors, considerUow);
    }

    public Task<KeyValuePair<string, TCacheItem?>[]> GetManyAsync(IEnumerable<string> keys, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.GetManyAsync(keys, hideErrors, considerUow, token);
    }

    public Task<TCacheItem?> GetAsync(string key, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.GetAsync(key, hideErrors, considerUow, token);
    }

    public TCacheItem? GetOrAdd(string key, Func<TCacheItem> factory, Func<DistributedCacheEntryOptions>? optionsFactory = null, bool? hideErrors = null, bool considerUow = false)
    {
        return InternalCache.GetOrAdd(key, factory, optionsFactory, hideErrors, considerUow);
    }

    public Task<TCacheItem?> GetOrAddAsync(string key, Func<Task<TCacheItem>> factory, Func<DistributedCacheEntryOptions>? optionsFactory = null, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.GetOrAddAsync(key, factory, optionsFactory, hideErrors, considerUow, token);
    }

    public KeyValuePair<string, TCacheItem?>[] GetOrAddMany(IEnumerable<string> keys, Func<IEnumerable<string>, List<KeyValuePair<string, TCacheItem>>> factory, Func<DistributedCacheEntryOptions>? optionsFactory = null, bool? hideErrors = null, bool considerUow = false)
    {
        return InternalCache.GetOrAddMany(keys, factory, optionsFactory, hideErrors, considerUow);
    }

    public Task<KeyValuePair<string, TCacheItem?>[]> GetOrAddManyAsync(IEnumerable<string> keys, Func<IEnumerable<string>, Task<List<KeyValuePair<string, TCacheItem>>>> factory, Func<DistributedCacheEntryOptions>? optionsFactory = null, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.GetOrAddManyAsync(keys, factory, optionsFactory, hideErrors, considerUow, token);
    }

    public void Set(string key, TCacheItem value, DistributedCacheEntryOptions? options = null, bool? hideErrors = null, bool considerUow = false)
    {
        InternalCache.Set(key, value, options, hideErrors, considerUow);
    }

    public Task SetAsync(string key, TCacheItem value, DistributedCacheEntryOptions? options = null, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.SetAsync(key, value, options, hideErrors, considerUow, token);
    }

    public void SetMany(IEnumerable<KeyValuePair<string, TCacheItem>> items, DistributedCacheEntryOptions? options = null, bool? hideErrors = null, bool considerUow = false)
    {
        InternalCache.SetMany(items, options, hideErrors, considerUow);
    }

    public Task SetManyAsync(IEnumerable<KeyValuePair<string, TCacheItem>> items, DistributedCacheEntryOptions? options = null, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.SetManyAsync(items, options, hideErrors, considerUow, token);
    }

    public void Refresh(string key, bool? hideErrors = null)
    {
        InternalCache.Refresh(key, hideErrors);
    }

    public Task RefreshAsync(string key, bool? hideErrors = null, CancellationToken token = default)
    {
        return InternalCache.RefreshAsync(key, hideErrors, token);
    }

    public void RefreshMany(IEnumerable<string> keys, bool? hideErrors = null)
    {
        InternalCache.RefreshMany(keys, hideErrors);
    }

    public Task RefreshManyAsync(IEnumerable<string> keys, bool? hideErrors = null, CancellationToken token = default)
    {
        return InternalCache.RefreshManyAsync(keys, hideErrors, token);
    }

    public void Remove(string key, bool? hideErrors = null, bool considerUow = false)
    {
        InternalCache.Remove(key, hideErrors, considerUow);
    }

    public Task RemoveAsync(string key, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default)
    {
        return InternalCache.RemoveAsync(key, hideErrors, considerUow, token);
    }

    public void RemoveMany(IEnumerable<string> keys, bool? hideErrors = null, bool considerUow = false)
    {
        InternalCache.RemoveMany(keys, hideErrors, considerUow);
    }

    public Task RemoveManyAsync(IEnumerable<string> keys, bool? hideErrors = null, bool considerUow = false,
        CancellationToken token = default)
    {
        return InternalCache.RemoveManyAsync(keys, hideErrors, considerUow, token);
    }
}

/// <summary>
/// Represents a distributed cache of <typeparamref name="TCacheItem" /> type.
/// Uses a generic cache key type of <typeparamref name="TCacheKey" /> type.
/// </summary>
/// <typeparam name="TCacheItem">The type of cache item being cached.</typeparam>
/// <typeparam name="TCacheKey">The type of cache key being used.</typeparam>
public class DistributedCache<TCacheItem, TCacheKey> : IDistributedCache<TCacheItem, TCacheKey>
    where TCacheItem : class
    where TCacheKey : notnull
{
    public const string UowCacheName = "AbpDistributedCache";

    public ILogger<DistributedCache<TCacheItem, TCacheKey>> Logger { get; set; }

    protected string CacheName { get; set; } = default!;

    protected bool IgnoreMultiTenancy { get; set; }

    protected IDistributedCache Cache { get; }

    protected ICancellationTokenProvider CancellationTokenProvider { get; }

    protected IDistributedCacheSerializer Serializer { get; }

    protected IDistributedCacheKeyNormalizer KeyNormalizer { get; }

    protected IServiceScopeFactory ServiceScopeFactory { get; }

    protected IUnitOfWorkManager UnitOfWorkManager { get; }

    protected SemaphoreSlim SyncSemaphore { get; }

    protected DistributedCacheEntryOptions DefaultCacheOptions = default!;

    private readonly AbpDistributedCacheOptions _distributedCacheOption;

    public DistributedCache(
        IOptions<AbpDistributedCacheOptions> distributedCacheOption,
        IDistributedCache cache,
        ICancellationTokenProvider cancellationTokenProvider,
        IDistributedCacheSerializer serializer,
        IDistributedCacheKeyNormalizer keyNormalizer,
        IServiceScopeFactory serviceScopeFactory,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _distributedCacheOption = distributedCacheOption.Value;
        Cache = cache;
        CancellationTokenProvider = cancellationTokenProvider;
        Logger = NullLogger<DistributedCache<TCacheItem, TCacheKey>>.Instance;
        Serializer = serializer;
        KeyNormalizer = keyNormalizer;
        ServiceScopeFactory = serviceScopeFactory;
        UnitOfWorkManager = unitOfWorkManager;

        SyncSemaphore = new SemaphoreSlim(1, 1);

        SetDefaultOptions();
    }

    protected virtual string NormalizeKey(TCacheKey key)
    {
        return KeyNormalizer.NormalizeKey(
            new DistributedCacheKeyNormalizeArgs(
                key.ToString()!,
                CacheName,
                IgnoreMultiTenancy
            )
        );
    }

    protected virtual DistributedCacheEntryOptions GetDefaultCacheEntryOptions()
    {
        foreach (var configure in _distributedCacheOption.CacheConfigurators)
        {
            var options = configure.Invoke(CacheName);
            if (options != null)
            {
                return options;
            }
        }

        return _distributedCacheOption.GlobalCacheEntryOptions;
    }

    protected virtual void SetDefaultOptions()
    {
        CacheName = CacheNameAttribute.GetCacheName(typeof(TCacheItem));

        //IgnoreMultiTenancy
        IgnoreMultiTenancy = typeof(TCacheItem).IsDefined(typeof(IgnoreMultiTenancyAttribute), true);

        //Configure default cache entry options
        DefaultCacheOptions = GetDefaultCacheEntryOptions();
    }

    /// <summary>
    /// Gets a cache item with the given key. If no cache item is found for the given key then returns null.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <returns>The cache item, or null.</returns>
    public virtual TCacheItem? Get(
        TCacheKey key,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        string? normalizedKey = null;
        if (ShouldConsiderUow(considerUow))
        {
            if (!TryNormalizeKey(key, hideErrors, out var uowKey))
            {
                return null;
            }

            if (GetUnitOfWorkCache().TryGetUowValue(uowKey, out var uowValue))
            {
                return uowValue;
            }

            normalizedKey = uowKey;
        }

        byte[]? cachedBytes;

        try
        {
            cachedBytes = Cache.Get(normalizedKey ?? NormalizeKey(key));
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return null;
            }

            throw;
        }

        return ToCacheItem(cachedBytes);
    }

    public virtual KeyValuePair<TCacheKey, TCacheItem?>[] GetMany(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        var keyArray = keys.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            return GetManyFallback(
                keyArray,
                hideErrors,
                considerUow
            );
        }

        if (ShouldConsiderUow(considerUow))
        {
            return GetManyWithUnitOfWork(keyArray, cacheSupportsMultipleItems, hideErrors)?.ToCacheItems()
                   ?? ToCacheItemsWithDefaultValues(keyArray);
        }

        var notCachedKeys = new List<TCacheKey>();
        var cachedValues = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;
        byte[]?[] cachedBytes;

        var readKeys = notCachedKeys.Any() ? notCachedKeys.ToArray() : keyArray;
        try
        {
            cachedBytes = cacheSupportsMultipleItems.GetMany(readKeys.Select(NormalizeKey));
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return ToCacheItemsWithDefaultValues(keyArray);
            }

            throw;
        }

        return cachedValues.Concat(ToCacheItems(cachedBytes, readKeys)).ToArray();
    }

    protected virtual KeyValuePair<TCacheKey, TCacheItem?>[] GetManyFallback(
        TCacheKey[] keys,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            return keys
                .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(
                        key,
                        Get(key, false, considerUow)
                    )
                ).ToArray();
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return ToCacheItemsWithDefaultValues(keys);
            }

            throw;
        }
    }

    public virtual async Task<KeyValuePair<TCacheKey, TCacheItem?>[]> GetManyAsync(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var keyArray = keys.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            return await GetManyFallbackAsync(
                keyArray,
                hideErrors,
                considerUow,
                token
            );
        }

        if (ShouldConsiderUow(considerUow))
        {
            return (await GetManyWithUnitOfWorkAsync(keyArray, cacheSupportsMultipleItems, hideErrors, CancellationTokenProvider.FallbackToProvider(token)))?.ToCacheItems()
                   ?? ToCacheItemsWithDefaultValues(keyArray);
        }

        var notCachedKeys = new List<TCacheKey>();
        var cachedValues = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;
        byte[]?[] cachedBytes;

        var readKeys = notCachedKeys.Any() ? notCachedKeys.ToArray() : keyArray;

        try
        {
            cachedBytes = await cacheSupportsMultipleItems.GetManyAsync(
                readKeys.Select(NormalizeKey),
                CancellationTokenProvider.FallbackToProvider(token)
            );
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return ToCacheItemsWithDefaultValues(keyArray);
            }

            throw;
        }

        return cachedValues.Concat(ToCacheItems(cachedBytes, readKeys)).ToArray();
    }

    protected virtual async Task<KeyValuePair<TCacheKey, TCacheItem?>[]> GetManyFallbackAsync(
        TCacheKey[] keys,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            var result = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

            foreach (var key in keys)
            {
                result.Add(new KeyValuePair<TCacheKey, TCacheItem?>(
                    key,
                    await GetAsync(key, false, considerUow, token: token))
                );
            }

            return result.ToArray();
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return ToCacheItemsWithDefaultValues(keys);
            }

            throw;
        }
    }

    /// <summary>
    /// Gets a cache item with the given key. If no cache item is found for the given key then returns null.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <param name="token">The <see cref="T:System.Threading.CancellationToken" /> for the task.</param>
    /// <returns>The cache item, or null.</returns>
    public virtual async Task<TCacheItem?> GetAsync(
        TCacheKey key,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        string? normalizedKey = null;
        if (ShouldConsiderUow(considerUow))
        {
            normalizedKey = await NormalizeKeyOrNullAsync(key, hideErrors);
            if (normalizedKey == null)
            {
                return null;
            }

            if (GetUnitOfWorkCache().TryGetUowValue(normalizedKey, out var uowValue))
            {
                return uowValue;
            }
        }

        byte[]? cachedBytes;

        try
        {
            cachedBytes = await Cache.GetAsync(
                normalizedKey ?? NormalizeKey(key),
                CancellationTokenProvider.FallbackToProvider(token)
            );
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return null;
            }

            throw;
        }

        if (cachedBytes == null)
        {
            return null;
        }

        return Serializer.Deserialize<TCacheItem>(cachedBytes);
    }

    /// <summary>
    /// Gets or Adds a cache item with the given key. If no cache item is found for the given key then adds a cache item
    /// provided by <paramref name="factory" /> delegate and returns the provided cache item.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="factory">The factory delegate is used to provide the cache item when no cache item is found for the given <paramref name="key" />.</param>
    /// <param name="optionsFactory">The cache options for the factory delegate.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <returns>The cache item.</returns>
    public virtual TCacheItem? GetOrAdd(
        TCacheKey key,
        Func<TCacheItem> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory = null,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        var value = Get(key, hideErrors, considerUow);
        if (value != null)
        {
            return value;
        }

        using (SyncSemaphore.Lock())
        {
            value = Get(key, hideErrors, considerUow);
            if (value != null)
            {
                return value;
            }

            value = factory();

            Set(key, value, optionsFactory?.Invoke(), hideErrors, considerUow);
        }

        return value;
    }

    /// <summary>
    /// Gets or Adds a cache item with the given key. If no cache item is found for the given key then adds a cache item
    /// provided by <paramref name="factory" /> delegate and returns the provided cache item.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="factory">The factory delegate is used to provide the cache item when no cache item is found for the given <paramref name="key" />.</param>
    /// <param name="optionsFactory">The cache options for the factory delegate.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <param name="token">The <see cref="T:System.Threading.CancellationToken" /> for the task.</param>
    /// <returns>The cache item.</returns>
    public virtual async Task<TCacheItem?> GetOrAddAsync(
        TCacheKey key,
        Func<Task<TCacheItem>> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        token = CancellationTokenProvider.FallbackToProvider(token);
        var value = await GetAsync(key, hideErrors, considerUow, token);
        if (value != null)
        {
            return value;
        }

        using (await SyncSemaphore.LockAsync(token))
        {
            value = await GetAsync(key, hideErrors, considerUow, token);
            if (value != null)
            {
                return value;
            }

            value = await factory();

            await SetAsync(key, value, optionsFactory?.Invoke(), hideErrors, considerUow, token);
        }

        return value;
    }

    public KeyValuePair<TCacheKey, TCacheItem?>[] GetOrAddMany(
        IEnumerable<TCacheKey> keys,
        Func<IEnumerable<TCacheKey>, List<KeyValuePair<TCacheKey, TCacheItem>>> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory = null,
        bool? hideErrors = null,
        bool considerUow = false)
    {

        KeyValuePair<TCacheKey, TCacheItem?>[] result;
        var keyArray = keys.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            result = GetManyFallback(
                keyArray,
                hideErrors,
                considerUow
            );
        }
        else if (ShouldConsiderUow(considerUow))
        {
            return GetOrAddManyWithUnitOfWork(keyArray, cacheSupportsMultipleItems, factory, optionsFactory, hideErrors);
        }
        else
        {
            var notCachedKeys = new List<TCacheKey>();
            var cachedValues = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;
            byte[]?[] cachedBytes;

            var readKeys = notCachedKeys.Any() ? notCachedKeys.ToArray() : keyArray;
            try
            {
                cachedBytes = cacheSupportsMultipleItems.GetMany(readKeys.Select(NormalizeKey));
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    HandleException(ex);
                    return ToCacheItemsWithDefaultValues(keyArray);
                }

                throw;
            }

            result = cachedValues.Concat(ToCacheItems(cachedBytes, readKeys)).ToArray();
        }

        var resultMap = result
            .Where(x => x.Value != null)
            .ToDictionary(x => x.Key, x => x.Value);

        if (resultMap.Count == keyArray.Length)
        {
            return keyArray
                .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(key, resultMap[key]))
                .ToArray();
        }

        var missingKeys = keyArray.Where(key => !resultMap.ContainsKey(key)).ToList();
        var missingValues = factory.Invoke(missingKeys).ToArray();

        SetMany(missingValues, optionsFactory?.Invoke(), hideErrors, considerUow);

        foreach (var pair in missingValues)
        {
            resultMap[pair.Key] = pair.Value;
        }

        return keyArray
            .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(key, resultMap.GetOrDefault(key)))
            .ToArray();
    }


    public async Task<KeyValuePair<TCacheKey, TCacheItem?>[]> GetOrAddManyAsync(
        IEnumerable<TCacheKey> keys,
        Func<IEnumerable<TCacheKey>, Task<List<KeyValuePair<TCacheKey, TCacheItem>>>> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        KeyValuePair<TCacheKey, TCacheItem?>[] result;
        var keyArray = keys.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            result = await GetManyFallbackAsync(
                keyArray,
                hideErrors,
                considerUow, token);
        }
        else if (ShouldConsiderUow(considerUow))
        {
            return await GetOrAddManyWithUnitOfWorkAsync(keyArray, cacheSupportsMultipleItems, factory, optionsFactory, hideErrors, token);
        }
        else
        {
            var notCachedKeys = new List<TCacheKey>();
            var cachedValues = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;
            byte[]?[] cachedBytes;

            var readKeys = notCachedKeys.Any() ? notCachedKeys.ToArray() : keyArray;
            try
            {
                cachedBytes = await cacheSupportsMultipleItems.GetManyAsync(readKeys.Select(NormalizeKey), token);
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    await HandleExceptionAsync(ex);
                    return ToCacheItemsWithDefaultValues(keyArray);
                }

                throw;
            }

            result = cachedValues.Concat(ToCacheItems(cachedBytes, readKeys)).ToArray();
        }

        var resultMap = result
            .Where(x => x.Value != null)
            .ToDictionary(x => x.Key, x => x.Value);

        if (resultMap.Count == keyArray.Length)
        {
            return keyArray
                .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(key, resultMap[key]))
                .ToArray();
        }

        var missingKeys = keyArray.Where(key => !resultMap.ContainsKey(key)).ToList();
        var missingValues = (await factory.Invoke(missingKeys)).ToArray();

        await SetManyAsync(missingValues, optionsFactory?.Invoke(), hideErrors, considerUow, token);

        foreach (var pair in missingValues)
        {
            resultMap[pair.Key] = pair.Value;
        }

        return keyArray
            .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(key, resultMap.GetOrDefault(key)))
            .ToArray();
    }

    /// <summary>
    /// Sets the cache item value for the provided key.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="value">The cache item value to set in the cache.</param>
    /// <param name="options">The cache options for the value.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    public virtual void Set(
        TCacheKey key,
        TCacheItem value,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        void SetRealCache(string? normalizedKey)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                Cache.Set(
                    normalizedKey ?? NormalizeKey(key),
                    Serializer.Serialize(value),
                    options ?? DefaultCacheOptions
                );
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    HandleException(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            if (value == null || !TryNormalizeKey(key, hideErrors, out var normalizedKey))
            {
                return;
            }

            GetUnitOfWorkCache().SetUowValue(normalizedKey, value);

            UnitOfWorkManager.Current?.OnCompleted(() =>
            {
                SetRealCache(normalizedKey);
                return Task.CompletedTask;
            });
        }
        else
        {
            SetRealCache(null);
        }
    }
    /// <summary>
    /// Sets the cache item value for the provided key.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="value">The cache item value to set in the cache.</param>
    /// <param name="options">The cache options for the value.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <param name="token">The <see cref="T:System.Threading.CancellationToken" /> for the task.</param>
    /// <returns>The <see cref="T:System.Threading.Tasks.Task" /> indicating that the operation is asynchronous.</returns>
    public virtual async Task SetAsync(
        TCacheKey key,
        TCacheItem value,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        async Task SetRealCache(string? normalizedKey)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                await Cache.SetAsync(
                    normalizedKey ?? NormalizeKey(key),
                    Serializer.Serialize(value),
                    options ?? DefaultCacheOptions,
                    CancellationTokenProvider.FallbackToProvider(token)
                );
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    await HandleExceptionAsync(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            if (value == null)
            {
                return;
            }

            var normalizedKey = await NormalizeKeyOrNullAsync(key, hideErrors);
            if (normalizedKey == null)
            {
                return;
            }

            GetUnitOfWorkCache().SetUowValue(normalizedKey, value);

            UnitOfWorkManager.Current?.OnCompleted(() => SetRealCache(normalizedKey));
        }
        else
        {
            await SetRealCache(null);
        }
    }

    public void SetMany(
        IEnumerable<KeyValuePair<TCacheKey, TCacheItem>> items,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        var itemsArray = items.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            SetManyFallback(
                itemsArray,
                options,
                hideErrors,
                considerUow
            );

            return;
        }

        void SetRealCache(Func<KeyValuePair<string, byte[]>[]> rawCacheItemsFactory)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                cacheSupportsMultipleItems.SetMany(
                    rawCacheItemsFactory(),
                    options ?? DefaultCacheOptions
                );
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    HandleException(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            var uowItems = itemsArray.Where(x => x.Value != null).ToArray();
            if (uowItems.Length == 0)
            {
                return;
            }

            var normalizedKeys = TryNormalizeKeys(uowItems.Select(x => x.Key).ToArray(), hideErrors);
            if (normalizedKeys == null)
            {
                return;
            }

            var uowCache = GetUnitOfWorkCache();
            for (var i = 0; i < uowItems.Length; i++)
            {
                uowCache.SetUowValue(normalizedKeys[i], uowItems[i].Value);
            }

            var currentTenant = UnitOfWorkManager.Current!.ServiceProvider.GetRequiredService<ICurrentTenant>();
            var tenantId = currentTenant.Id;
            var tenantName = currentTenant.Name;

            KeyValuePair<string, byte[]>[] ToRawCacheItemsOfRegisteredTenant()
            {
                using (currentTenant.Change(tenantId, tenantName))
                {
                    return ToRawCacheItems(uowItems);
                }
            }

            UnitOfWorkManager.Current?.OnCompleted(() =>
            {
                SetRealCache(ToRawCacheItemsOfRegisteredTenant);
                return Task.CompletedTask;
            });
        }
        else
        {
            SetRealCache(() => ToRawCacheItems(itemsArray));
        }
    }

    protected virtual void SetManyFallback(
        KeyValuePair<TCacheKey, TCacheItem>[] items,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            foreach (var item in items)
            {
                Set(
                    item.Key,
                    item.Value,
                    options,
                    false,
                    considerUow
                );
            }
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return;
            }

            throw;
        }
    }

    public virtual async Task SetManyAsync(
        IEnumerable<KeyValuePair<TCacheKey, TCacheItem>> items,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var itemsArray = items.ToArray();

        var cacheSupportsMultipleItems = Cache as ICacheSupportsMultipleItems;
        if (cacheSupportsMultipleItems == null)
        {
            await SetManyFallbackAsync(
                itemsArray,
                options,
                hideErrors,
                considerUow,
                token
            );

            return;
        }

        async Task SetRealCache(Func<KeyValuePair<string, byte[]>[]> rawCacheItemsFactory)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                await cacheSupportsMultipleItems.SetManyAsync(
                    rawCacheItemsFactory(),
                    options ?? DefaultCacheOptions,
                    CancellationTokenProvider.FallbackToProvider(token)
                );
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    await HandleExceptionAsync(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            var uowItems = itemsArray.Where(x => x.Value != null).ToArray();
            if (uowItems.Length == 0)
            {
                return;
            }

            var normalizedKeys = await NormalizeKeysOrNullAsync(uowItems.Select(x => x.Key).ToArray(), hideErrors);
            if (normalizedKeys == null)
            {
                return;
            }

            var uowCache = GetUnitOfWorkCache();
            for (var i = 0; i < uowItems.Length; i++)
            {
                uowCache.SetUowValue(normalizedKeys[i], uowItems[i].Value);
            }

            var currentTenant = UnitOfWorkManager.Current!.ServiceProvider.GetRequiredService<ICurrentTenant>();
            var tenantId = currentTenant.Id;
            var tenantName = currentTenant.Name;

            KeyValuePair<string, byte[]>[] ToRawCacheItemsOfRegisteredTenant()
            {
                using (currentTenant.Change(tenantId, tenantName))
                {
                    return ToRawCacheItems(uowItems);
                }
            }

            UnitOfWorkManager.Current?.OnCompleted(() => SetRealCache(ToRawCacheItemsOfRegisteredTenant));
        }
        else
        {
            await SetRealCache(() => ToRawCacheItems(itemsArray));
        }
    }

    protected virtual async Task SetManyFallbackAsync(
        KeyValuePair<TCacheKey, TCacheItem>[] items,
        DistributedCacheEntryOptions? options = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            foreach (var item in items)
            {
                await SetAsync(
                    item.Key,
                    item.Value,
                    options,
                    false,
                    considerUow,
                    token: token
                );
            }
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return;
            }

            throw;
        }
    }

    /// <summary>
    /// Refreshes the cache value of the given key, and resets its sliding expiration timeout.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    public virtual void Refresh(
        TCacheKey key,
        bool? hideErrors = null)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            Cache.Refresh(NormalizeKey(key));
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return;
            }

            throw;
        }
    }

    /// <summary>
    /// Refreshes the cache value of the given key, and resets its sliding expiration timeout.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="token">The <see cref="T:System.Threading.CancellationToken" /> for the task.</param>
    /// <returns>The <see cref="T:System.Threading.Tasks.Task" /> indicating that the operation is asynchronous.</returns>
    public virtual async Task RefreshAsync(
        TCacheKey key,
        bool? hideErrors = null,
        CancellationToken token = default)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            await Cache.RefreshAsync(NormalizeKey(key), CancellationTokenProvider.FallbackToProvider(token));
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return;
            }

            throw;
        }
    }

    public virtual void RefreshMany(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            if (Cache is ICacheSupportsMultipleItems cacheSupportsMultipleItems)
            {
                cacheSupportsMultipleItems.RefreshMany(keys.Select(NormalizeKey));
            }
            else
            {
                foreach (var key in keys)
                {
                    Cache.Refresh(NormalizeKey(key));
                }
            }
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return;
            }

            throw;
        }
    }

    public virtual async Task RefreshManyAsync(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null,
        CancellationToken token = default)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        try
        {
            if (Cache is ICacheSupportsMultipleItems cacheSupportsMultipleItems)
            {
                await cacheSupportsMultipleItems.RefreshManyAsync(keys.Select(NormalizeKey), token);
            }
            else
            {
                foreach (var key in keys)
                {
                    await Cache.RefreshAsync(NormalizeKey(key), token);
                }
            }
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return;
            }

            throw;
        }
    }

    /// <summary>
    /// Removes the cache item for given key from cache.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    public virtual void Remove(
        TCacheKey key,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        void RemoveRealCache(string? normalizedKey)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                Cache.Remove(normalizedKey ?? NormalizeKey(key));
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    HandleException(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            if (!TryNormalizeKey(key, hideErrors, out var normalizedKey))
            {
                return;
            }

            GetUnitOfWorkCache().MarkUowValueRemoved(normalizedKey);

            UnitOfWorkManager.Current?.OnCompleted(() =>
            {
                RemoveRealCache(normalizedKey);
                return Task.CompletedTask;
            });
        }
        else
        {
            RemoveRealCache(null);
        }
    }

    /// <summary>
    /// Removes the cache item for given key from cache.
    /// </summary>
    /// <param name="key">The key of cached item to be retrieved from the cache.</param>
    /// <param name="hideErrors">Indicates to throw or hide the exceptions for the distributed cache.</param>
    /// <param name="considerUow">This will store the cache in the current unit of work until the end of the current unit of work does not really affect the cache.</param>
    /// <param name="token">The <see cref="T:System.Threading.CancellationToken" /> for the task.</param>
    /// <returns>The <see cref="T:System.Threading.Tasks.Task" /> indicating that the operation is asynchronous.</returns>
    public virtual async Task RemoveAsync(
        TCacheKey key,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        async Task RemoveRealCache(string? normalizedKey)
        {
            hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

            try
            {
                await Cache.RemoveAsync(normalizedKey ?? NormalizeKey(key), CancellationTokenProvider.FallbackToProvider(token));
            }
            catch (Exception ex)
            {
                if (hideErrors == true)
                {
                    await HandleExceptionAsync(ex);
                    return;
                }

                throw;
            }
        }

        if (ShouldConsiderUow(considerUow))
        {
            var normalizedKey = await NormalizeKeyOrNullAsync(key, hideErrors);
            if (normalizedKey == null)
            {
                return;
            }

            GetUnitOfWorkCache().MarkUowValueRemoved(normalizedKey);

            UnitOfWorkManager.Current?.OnCompleted(() => RemoveRealCache(normalizedKey));
        }
        else
        {
            await RemoveRealCache(null);
        }
    }

    public void RemoveMany(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null,
        bool considerUow = false)
    {
        var keyArray = keys.ToArray();

        if (Cache is ICacheSupportsMultipleItems cacheSupportsMultipleItems)
        {
            void RemoveRealCache(string[]? normalizedKeys)
            {
                hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

                try
                {
                    cacheSupportsMultipleItems.RemoveMany(
                        normalizedKeys ?? keyArray.Select(NormalizeKey)
                    );
                }
                catch (Exception ex)
                {
                    if (hideErrors == true)
                    {
                        HandleException(ex);
                        return;
                    }

                    throw;
                }
            }

            if (ShouldConsiderUow(considerUow))
            {
                var normalizedKeys = TryNormalizeKeys(keyArray, hideErrors);
                if (normalizedKeys == null)
                {
                    return;
                }

                var uowCache = GetUnitOfWorkCache();
                foreach (var normalizedKey in normalizedKeys)
                {
                    uowCache.MarkUowValueRemoved(normalizedKey);
                }

                UnitOfWorkManager.Current?.OnCompleted(() =>
                {
                    RemoveRealCache(normalizedKeys);
                    return Task.CompletedTask;
                });
            }
            else
            {
                RemoveRealCache(null);
            }
        }
        else
        {
            foreach (var key in keyArray)
            {
                Remove(key, hideErrors, considerUow);
            }
        }
    }

    public async Task RemoveManyAsync(
        IEnumerable<TCacheKey> keys,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var keyArray = keys.ToArray();

        if (Cache is ICacheSupportsMultipleItems cacheSupportsMultipleItems)
        {
            async Task RemoveRealCache(string[]? normalizedKeys)
            {
                hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

                try
                {
                    await cacheSupportsMultipleItems.RemoveManyAsync(
                        normalizedKeys ?? keyArray.Select(NormalizeKey), token);
                }
                catch (Exception ex)
                {
                    if (hideErrors == true)
                    {
                        await HandleExceptionAsync(ex);
                        return;
                    }

                    throw;
                }
            }

            if (ShouldConsiderUow(considerUow))
            {
                var normalizedKeys = await NormalizeKeysOrNullAsync(keyArray, hideErrors);
                if (normalizedKeys == null)
                {
                    return;
                }

                var uowCache = GetUnitOfWorkCache();
                foreach (var normalizedKey in normalizedKeys)
                {
                    uowCache.MarkUowValueRemoved(normalizedKey);
                }

                UnitOfWorkManager.Current?.OnCompleted(() => RemoveRealCache(normalizedKeys));
            }
            else
            {
                await RemoveRealCache(null);
            }
        }
        else
        {
            foreach (var key in keyArray)
            {
                await RemoveAsync(key, hideErrors, considerUow, token);
            }
        }
    }

    protected virtual void HandleException(Exception ex)
    {
        _ = HandleExceptionAsync(ex);
    }

    protected virtual async Task HandleExceptionAsync(Exception ex)
    {
        Logger.LogException(ex, LogLevel.Warning);

        using (var scope = ServiceScopeFactory.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IExceptionNotifier>()
                .NotifyAsync(new ExceptionNotificationContext(ex, LogLevel.Warning));
        }
    }

    protected virtual KeyValuePair<TCacheKey, TCacheItem?>[] ToCacheItems(byte[]?[] itemBytes, TCacheKey[] itemKeys)
    {
        if (itemBytes.Length != itemKeys.Length)
        {
            throw new AbpException("count of the item bytes should be same with the count of the given keys");
        }

        var result = new List<KeyValuePair<TCacheKey, TCacheItem?>>();

        for (var i = 0; i < itemKeys.Length; i++)
        {
            result.Add(
                new KeyValuePair<TCacheKey, TCacheItem?>(
                    itemKeys[i],
                    ToCacheItem(itemBytes[i])
                )
            );
        }

        return result.ToArray();
    }

    protected virtual TCacheItem? ToCacheItem(byte[]? bytes)
    {
        if (bytes == null)
        {
            return null;
        }

        return Serializer.Deserialize<TCacheItem>(bytes);
    }


    protected virtual KeyValuePair<string, byte[]>[] ToRawCacheItems(KeyValuePair<TCacheKey, TCacheItem>[] items)
    {
        return items
            .Select(i => new KeyValuePair<string, byte[]>(
                    NormalizeKey(i.Key),
                    Serializer.Serialize(i.Value)
                )
            ).ToArray();
    }

    private static KeyValuePair<TCacheKey, TCacheItem?>[] ToCacheItemsWithDefaultValues(TCacheKey[] keys)
    {
        return keys
            .Select(key => new KeyValuePair<TCacheKey, TCacheItem?>(key, default))
            .ToArray();
    }

    protected virtual bool ShouldConsiderUow(bool considerUow)
    {
        return considerUow && UnitOfWorkManager.Current != null;
    }

    protected virtual string GetUnitOfWorkCacheKey()
    {
        return UowCacheName + CacheName;
    }

    protected virtual Dictionary<string, UnitOfWorkCacheItem<TCacheItem>> GetUnitOfWorkCache()
    {
        if (UnitOfWorkManager.Current == null)
        {
            throw new AbpException($"There is no active UOW.");
        }

        return UnitOfWorkManager.Current.GetOrAddItem(GetUnitOfWorkCacheKey(),
            key => new Dictionary<string, UnitOfWorkCacheItem<TCacheItem>>());
    }

    private bool TryNormalizeKey(TCacheKey key, bool? hideErrors, out string normalizedKey)
    {
        try
        {
            normalizedKey = NormalizeKey(key);
            return true;
        }
        catch (Exception ex)
        {
            if ((hideErrors ?? _distributedCacheOption.HideErrors) == true)
            {
                HandleException(ex);
                normalizedKey = default!;
                return false;
            }

            throw;
        }
    }

    private string[]? TryNormalizeKeys(TCacheKey[] keys, bool? hideErrors)
    {
        try
        {
            return keys.Select(NormalizeKey).ToArray();
        }
        catch (Exception ex)
        {
            if ((hideErrors ?? _distributedCacheOption.HideErrors) == true)
            {
                HandleException(ex);
                return null;
            }

            throw;
        }
    }

    private async Task<string?> NormalizeKeyOrNullAsync(TCacheKey key, bool? hideErrors)
    {
        try
        {
            return NormalizeKey(key);
        }
        catch (Exception ex)
        {
            if ((hideErrors ?? _distributedCacheOption.HideErrors) == true)
            {
                await HandleExceptionAsync(ex);
                return null;
            }

            throw;
        }
    }

    private async Task<string[]?> NormalizeKeysOrNullAsync(TCacheKey[] keys, bool? hideErrors)
    {
        try
        {
            return keys.Select(NormalizeKey).ToArray();
        }
        catch (Exception ex)
        {
            if ((hideErrors ?? _distributedCacheOption.HideErrors) == true)
            {
                await HandleExceptionAsync(ex);
                return null;
            }

            throw;
        }
    }

    private UnitOfWorkBatch? GetManyWithUnitOfWork(
        TCacheKey[] keys,
        ICacheSupportsMultipleItems cache,
        bool? hideErrors)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        var normalizedKeys = TryNormalizeKeys(keys, hideErrors);
        if (normalizedKeys == null)
        {
            return null;
        }

        var batch = new UnitOfWorkBatch(keys, normalizedKeys);
        var readKeys = batch.ResolveFromUnitOfWork(GetUnitOfWorkCache());
        if (readKeys.Length == 0)
        {
            return batch;
        }

        byte[]?[] cachedBytes;

        try
        {
            cachedBytes = cache.GetMany(readKeys.Select(x => x.Value));
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                HandleException(ex);
                return null;
            }

            throw;
        }

        batch.AddValues(ToCacheItems(cachedBytes, readKeys.Select(x => x.Key).ToArray()));
        return batch;
    }

    private async Task<UnitOfWorkBatch?> GetManyWithUnitOfWorkAsync(
        TCacheKey[] keys,
        ICacheSupportsMultipleItems cache,
        bool? hideErrors,
        CancellationToken token)
    {
        hideErrors = hideErrors ?? _distributedCacheOption.HideErrors;

        var normalizedKeys = await NormalizeKeysOrNullAsync(keys, hideErrors);
        if (normalizedKeys == null)
        {
            return null;
        }

        var batch = new UnitOfWorkBatch(keys, normalizedKeys);
        var readKeys = batch.ResolveFromUnitOfWork(GetUnitOfWorkCache());
        if (readKeys.Length == 0)
        {
            return batch;
        }

        byte[]?[] cachedBytes;

        try
        {
            cachedBytes = await cache.GetManyAsync(readKeys.Select(x => x.Value), token);
        }
        catch (Exception ex)
        {
            if (hideErrors == true)
            {
                await HandleExceptionAsync(ex);
                return null;
            }

            throw;
        }

        batch.AddValues(ToCacheItems(cachedBytes, readKeys.Select(x => x.Key).ToArray()));
        return batch;
    }

    private KeyValuePair<TCacheKey, TCacheItem?>[] GetOrAddManyWithUnitOfWork(
        TCacheKey[] keys,
        ICacheSupportsMultipleItems cache,
        Func<IEnumerable<TCacheKey>, List<KeyValuePair<TCacheKey, TCacheItem>>> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory,
        bool? hideErrors)
    {
        var batch = GetManyWithUnitOfWork(keys, cache, hideErrors);
        if (batch == null)
        {
            return ToCacheItemsWithDefaultValues(keys);
        }

        var missingKeys = batch.GetMissingKeys();
        if (!missingKeys.Any())
        {
            return batch.ToCacheItems();
        }

        var missingValues = factory.Invoke(missingKeys).ToArray();

        SetMany(missingValues, optionsFactory?.Invoke(), hideErrors, considerUow: true);

        batch.AddValues(missingValues.Select(x => new KeyValuePair<TCacheKey, TCacheItem?>(x.Key, x.Value)));
        return batch.ToCacheItems();
    }

    private async Task<KeyValuePair<TCacheKey, TCacheItem?>[]> GetOrAddManyWithUnitOfWorkAsync(
        TCacheKey[] keys,
        ICacheSupportsMultipleItems cache,
        Func<IEnumerable<TCacheKey>, Task<List<KeyValuePair<TCacheKey, TCacheItem>>>> factory,
        Func<DistributedCacheEntryOptions>? optionsFactory,
        bool? hideErrors,
        CancellationToken token)
    {
        var batch = await GetManyWithUnitOfWorkAsync(keys, cache, hideErrors, token);
        if (batch == null)
        {
            return ToCacheItemsWithDefaultValues(keys);
        }

        var missingKeys = batch.GetMissingKeys();
        if (!missingKeys.Any())
        {
            return batch.ToCacheItems();
        }

        var missingValues = (await factory.Invoke(missingKeys)).ToArray();

        await SetManyAsync(missingValues, optionsFactory?.Invoke(), hideErrors, considerUow: true, token);

        batch.AddValues(missingValues.Select(x => new KeyValuePair<TCacheKey, TCacheItem?>(x.Key, x.Value)));
        return batch.ToCacheItems();
    }

    private sealed class UnitOfWorkBatch
    {
        private readonly TCacheKey[] _keys;

        private readonly string[] _normalizedKeys;

        private readonly Dictionary<TCacheKey, string> _normalizedKeyMap = new();

        private readonly Dictionary<string, TCacheItem?> _values = new();

        public UnitOfWorkBatch(TCacheKey[] keys, string[] normalizedKeys)
        {
            _keys = keys;
            _normalizedKeys = normalizedKeys;

            for (var i = 0; i < keys.Length; i++)
            {
                _normalizedKeyMap[keys[i]] = normalizedKeys[i];
            }
        }

        public KeyValuePair<TCacheKey, string>[] ResolveFromUnitOfWork(Dictionary<string, UnitOfWorkCacheItem<TCacheItem>> uowCache)
        {
            var unresolvedKeys = new List<KeyValuePair<TCacheKey, string>>();
            var unresolvedNormalizedKeys = new HashSet<string>();

            for (var i = 0; i < _keys.Length; i++)
            {
                if (uowCache.TryGetUowValue(_normalizedKeys[i], out var value))
                {
                    _values[_normalizedKeys[i]] = value;
                }
                else if (unresolvedNormalizedKeys.Add(_normalizedKeys[i]))
                {
                    unresolvedKeys.Add(new KeyValuePair<TCacheKey, string>(_keys[i], _normalizedKeys[i]));
                }
            }

            return unresolvedKeys.ToArray();
        }

        public void AddValues(IEnumerable<KeyValuePair<TCacheKey, TCacheItem?>> items)
        {
            foreach (var item in items)
            {
                if (item.Value != null && _normalizedKeyMap.TryGetValue(item.Key, out var normalizedKey))
                {
                    _values[normalizedKey] = item.Value;
                }
            }
        }

        public List<TCacheKey> GetMissingKeys()
        {
            return _keys.Where((_, i) => _values.GetOrDefault(_normalizedKeys[i]) == null).ToList();
        }

        public KeyValuePair<TCacheKey, TCacheItem?>[] ToCacheItems()
        {
            return _keys
                .Select((key, i) => new KeyValuePair<TCacheKey, TCacheItem?>(key, _values.GetOrDefault(_normalizedKeys[i])))
                .ToArray();
        }
    }
}
