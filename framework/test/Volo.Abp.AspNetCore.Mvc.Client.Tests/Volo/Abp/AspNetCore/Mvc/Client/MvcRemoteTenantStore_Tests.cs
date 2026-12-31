using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Client;

public class MvcRemoteTenantStore_Tests : AbpAspNetCoreMvcClientTestBase
{
    [Fact]
    public async Task Should_Use_The_Same_Tenant_During_A_Request()
    {
        var tenant = new TenantConfiguration(Guid.NewGuid(), "acme", "ACME");
        var cache = GetRequiredService<IDistributedCache<TenantConfigurationCacheItem>>();
        await cache.SetAsync(TenantConfigurationCacheItem.CalculateCacheKey(tenant.Id), new TenantConfigurationCacheItem(tenant));
        await cache.SetAsync(TenantConfigurationCacheItem.CalculateCacheKey(tenant.NormalizedName), new TenantConfigurationCacheItem(tenant));

        var httpContext = new DefaultHttpContext { Items = Substitute.For<IDictionary<object, object>>() };
        GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        var tenantStore = GetRequiredService<MvcRemoteTenantStore>();
        var tenantById = await tenantStore.FindAsync(tenant.Id);
        var tenantByName = await tenantStore.FindAsync(tenant.NormalizedName);
        tenantById.Id.ShouldBe(tenant.Id);
        tenantByName.Id.ShouldBe(tenant.Id);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () => (
            ById: i % 2 == 0 ? await tenantStore.FindAsync(tenant.Id) : tenantStore.Find(tenant.Id),
            ByName: i % 2 == 0 ? await tenantStore.FindAsync(tenant.NormalizedName) : tenantStore.Find(tenant.NormalizedName)))));

        results.ShouldAllBe(x => ReferenceEquals(x.ById, tenantById) && ReferenceEquals(x.ByName, tenantByName));
        httpContext.Items.ReceivedCalls().ShouldBeEmpty();
    }
}
