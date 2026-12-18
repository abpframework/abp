using System.Collections.Generic;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.Uow;
using Volo.CmsKit.Admin.Menus;
using Volo.CmsKit.Blogs;
using Volo.CmsKit.GlobalFeatures;
using Xunit;

namespace Volo.CmsKit.Menus;

public class CacheInvalidationTiming_Tests : CmsKitApplicationTestBase
{
    [Fact]
    public async Task Menu_Cache_Should_Be_Removed_After_The_Unit_Of_Work_Completes()
    {
        var cache = GetRequiredService<IDistributedCache<List<MenuItemDto>>>();
        await cache.SetAsync(MenuApplicationConsts.MainMenuCacheKey, new List<MenuItemDto>());
        List<MenuItemDto> cachedWhenCommitted = null;

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await GetRequiredService<IMenuItemAdminAppService>().CreateAsync(new MenuItemCreateInput { DisplayName = "Timing", Url = "/timing", IsActive = true });
            // Registered before CompleteAsync publishes the entity events, so it runs right after the commit and
            // before the cache removals those handlers then defer to the completion of the unit of work.
            uow.OnCompleted(async () => cachedWhenCommitted = await cache.GetAsync(MenuApplicationConsts.MainMenuCacheKey));
            await uow.CompleteAsync();
        }

        cachedWhenCommitted.ShouldNotBeNull();
        (await cache.GetAsync(MenuApplicationConsts.MainMenuCacheKey)).ShouldBeNull();
    }

    [Fact]
    public async Task Blog_Feature_Cache_Should_Be_Removed_After_The_Unit_Of_Work_Completes()
    {
        var blogId = GetRequiredService<CmsKitTestData>().Blog_Id;
        var cache = GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>();
        var key = new BlogFeatureCacheKey(blogId, CommentsFeature.Name);
        await cache.SetAsync(key, new BlogFeatureCacheItem { FeatureName = CommentsFeature.Name, IsEnabled = true });
        BlogFeatureCacheItem cachedWhenCommitted = null;

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await GetRequiredService<BlogFeatureManager>().SetAsync(blogId, CommentsFeature.Name, false);
            uow.OnCompleted(async () => cachedWhenCommitted = await cache.GetAsync(key));
            await uow.CompleteAsync();
        }

        cachedWhenCommitted.ShouldNotBeNull();
        (await cache.GetAsync(key)).ShouldBeNull();
    }
}
