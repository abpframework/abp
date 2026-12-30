using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;

namespace Volo.Abp.Identity;

public class IdentityDynamicClaimsPrincipalContributorCache : ITransientDependency
{
    public ILogger<IdentityDynamicClaimsPrincipalContributorCache> Logger { get; set; }

    protected IDistributedCache<AbpDynamicClaimCacheItem> DynamicClaimCache { get; }
    protected ICurrentTenant CurrentTenant { get; }
    protected IdentityUserManager UserManager { get; }
    protected IUserClaimsPrincipalFactory<IdentityUser> UserClaimsPrincipalFactory { get; }
    protected IOptions<AbpClaimsPrincipalFactoryOptions> AbpClaimsPrincipalFactoryOptions { get; }
    protected IOptions<IdentityDynamicClaimsPrincipalContributorCacheOptions> CacheOptions { get; }

    public IdentityDynamicClaimsPrincipalContributorCache(
        IDistributedCache<AbpDynamicClaimCacheItem> dynamicClaimCache,
        ICurrentTenant currentTenant,
        IdentityUserManager userManager,
        IUserClaimsPrincipalFactory<IdentityUser> userClaimsPrincipalFactory,
        IOptions<AbpClaimsPrincipalFactoryOptions> abpClaimsPrincipalFactoryOptions,
        IOptions<IdentityDynamicClaimsPrincipalContributorCacheOptions> cacheOptions)
    {
        DynamicClaimCache = dynamicClaimCache;
        CurrentTenant = currentTenant;
        UserManager = userManager;
        UserClaimsPrincipalFactory = userClaimsPrincipalFactory;
        AbpClaimsPrincipalFactoryOptions = abpClaimsPrincipalFactoryOptions;
        CacheOptions = cacheOptions;

        Logger = NullLogger<IdentityDynamicClaimsPrincipalContributorCache>.Instance;
    }

    public virtual async Task<AbpDynamicClaimCacheItem> GetAsync(Guid userId, Guid? tenantId = null)
    {
        Logger.LogDebug($"Get dynamic claims cache for user: {userId}");

        using (CurrentTenant.Change(tenantId))
        {
            if (AbpClaimsPrincipalFactoryOptions.Value.DynamicClaims.IsNullOrEmpty())
            {
                var emptyCacheItem = new AbpDynamicClaimCacheItem();
                await DynamicClaimCache.SetAsync(AbpDynamicClaimCacheItem.CalculateCacheKey(userId, tenantId), emptyCacheItem, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = CacheOptions.Value.CacheAbsoluteExpiration
                });

                return emptyCacheItem;
            }

            return await DynamicClaimCache.GetOrAddAsync(AbpDynamicClaimCacheItem.CalculateCacheKey(userId, tenantId), async () =>
            {
                Logger.LogDebug($"Filling dynamic claims cache for user: {userId}");
                return await CreateCacheItemAsync(userId);
            }, () => new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheOptions.Value.CacheAbsoluteExpiration
            });
        }
    }

    /// <summary>
    /// Recomputes and overwrites the cached dynamic claims for the user without removing the
    /// existing item first. Concurrent refresh requests must not observe an empty cache window
    /// (Clear + refill races reject cookies on tiered / microservice clients).
    /// </summary>
    public virtual async Task RefreshAsync(Guid userId, Guid? tenantId = null)
    {
        Logger.LogDebug($"Refresh dynamic claims cache for user: {userId}");

        using (CurrentTenant.Change(tenantId))
        {
            AbpDynamicClaimCacheItem cacheItem;
            if (AbpClaimsPrincipalFactoryOptions.Value.DynamicClaims.IsNullOrEmpty())
            {
                cacheItem = new AbpDynamicClaimCacheItem();
            }
            else
            {
                cacheItem = await CreateCacheItemAsync(userId);
            }

            await DynamicClaimCache.SetAsync(
                AbpDynamicClaimCacheItem.CalculateCacheKey(userId, tenantId),
                cacheItem,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = CacheOptions.Value.CacheAbsoluteExpiration
                });
        }
    }

    public virtual async Task ClearAsync(Guid userId, Guid? tenantId = null)
    {
        Logger.LogDebug($"Remove dynamic claims cache for user: {userId}");

        // The cache key is tenant scoped, so remove it in the tenant that GetAsync and RefreshAsync write it in.
        using (CurrentTenant.Change(tenantId))
        {
            await DynamicClaimCache.RemoveAsync(AbpDynamicClaimCacheItem.CalculateCacheKey(userId, tenantId));
        }
    }

    protected virtual async Task<AbpDynamicClaimCacheItem> CreateCacheItemAsync(Guid userId)
    {
        var user = await UserManager.GetByIdAsync(userId);
        if (!user.IsActive)
        {
            // Handled like a deleted user: the principal is cleared and nothing is cached.
            throw new EntityNotFoundException($"The user is not active: {userId}");
        }

        var principal = await UserClaimsPrincipalFactory.CreateAsync(user);

        var dynamicClaims = new AbpDynamicClaimCacheItem();
        foreach (var claimType in AbpClaimsPrincipalFactoryOptions.Value.DynamicClaims)
        {
            var claims = principal.Claims.Where(x => x.Type == claimType).ToList();
            if (claims.Any())
            {
                dynamicClaims.Claims.AddRange(claims.Select(claim => new AbpDynamicClaim(claimType, claim.Value)));
            }
            else
            {
                dynamicClaims.Claims.Add(new AbpDynamicClaim(claimType, null));
            }
        }

        return dynamicClaims;
    }
}
