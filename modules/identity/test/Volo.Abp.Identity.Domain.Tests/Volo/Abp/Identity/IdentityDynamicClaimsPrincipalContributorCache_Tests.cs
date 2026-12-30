using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Volo.Abp.Identity;

public class IdentityDynamicClaimsPrincipalContributorCache_Tests : AbpIdentityDomainTestBase
{
    private readonly IdentityDynamicClaimsPrincipalContributorCache _cache;
    private readonly IDistributedCache<AbpDynamicClaimCacheItem> _distributedCache;
    private readonly IdentityTestData _testData;
    private readonly ICurrentTenant _currentTenant;

    public IdentityDynamicClaimsPrincipalContributorCache_Tests()
    {
        _cache = GetRequiredService<IdentityDynamicClaimsPrincipalContributorCache>();
        _distributedCache = GetRequiredService<IDistributedCache<AbpDynamicClaimCacheItem>>();
        _testData = GetRequiredService<IdentityTestData>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
    }

    [Fact]
    public async Task RefreshAsync_Should_Overwrite_Cache_Without_Clearing_First()
    {
        var cacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, null);

        await _distributedCache.SetAsync(cacheKey, new AbpDynamicClaimCacheItem());

        await _cache.RefreshAsync(_testData.UserJohnId);

        var item = await _distributedCache.GetAsync(cacheKey);
        item.ShouldNotBeNull();
        item.Claims.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_Should_Keep_Cache_Populated_Across_Parallel_Calls()
    {
        var cacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, null);

        await Task.WhenAll(
            _cache.RefreshAsync(_testData.UserJohnId),
            _cache.RefreshAsync(_testData.UserJohnId),
            _cache.RefreshAsync(_testData.UserJohnId));

        var item = await _distributedCache.GetAsync(cacheKey);
        item.ShouldNotBeNull();
        item.Claims.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task ClearAsync_Should_Remove_The_Cache_Of_A_Tenant_User_From_The_Host()
    {
        var tenantId = Guid.NewGuid();
        var cacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, tenantId);
        using (_currentTenant.Change(tenantId))
        {
            await _distributedCache.SetAsync(cacheKey, new AbpDynamicClaimCacheItem());
        }

        await _cache.ClearAsync(_testData.UserJohnId, tenantId);

        using (_currentTenant.Change(tenantId))
        {
            (await _distributedCache.GetAsync(cacheKey)).ShouldBeNull();
        }
    }

    [Fact]
    public async Task ClearAsync_Should_Only_Remove_The_Cache_Of_The_Given_Tenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var cacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, tenantId);
        var otherCacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, otherTenantId);
        using (_currentTenant.Change(tenantId))
        {
            await _distributedCache.SetAsync(cacheKey, new AbpDynamicClaimCacheItem());
        }
        using (_currentTenant.Change(otherTenantId))
        {
            await _distributedCache.SetAsync(otherCacheKey, new AbpDynamicClaimCacheItem());

            await _cache.ClearAsync(_testData.UserJohnId, tenantId);

            (await _distributedCache.GetAsync(otherCacheKey)).ShouldNotBeNull();
        }

        using (_currentTenant.Change(tenantId))
        {
            (await _distributedCache.GetAsync(cacheKey)).ShouldBeNull();
        }
    }

    [Fact]
    public async Task GetAsync_Should_Cache_The_Empty_Claims_In_The_Tenant_Of_The_User()
    {
        GetRequiredService<IOptions<AbpClaimsPrincipalFactoryOptions>>().Value.DynamicClaims.Clear();
        var tenantId = Guid.NewGuid();
        var cacheKey = AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, tenantId);

        await _cache.GetAsync(_testData.UserJohnId, tenantId);

        (await _distributedCache.GetAsync(cacheKey)).ShouldBeNull();
        using (_currentTenant.Change(tenantId))
        {
            (await _distributedCache.GetAsync(cacheKey)).ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task RefreshAsync_Should_Not_Fill_The_Cache_Of_An_Inactive_User()
    {
        var userManager = GetRequiredService<IdentityUserManager>();
        await UsingUowAsync(async () =>
        {
            var user = await userManager.GetByIdAsync(_testData.UserJohnId);
            user.SetIsActive(false);
            (await userManager.UpdateAsync(user)).CheckErrors();
        });

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _cache.RefreshAsync(_testData.UserJohnId));

        (await _distributedCache.GetAsync(AbpDynamicClaimCacheItem.CalculateCacheKey(_testData.UserJohnId, null))).ShouldBeNull();
    }
}
