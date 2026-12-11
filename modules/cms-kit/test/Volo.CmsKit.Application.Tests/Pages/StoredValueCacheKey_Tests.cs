using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.CmsKit.Blogs;
using Volo.CmsKit.Public.Pages;
using Xunit;

namespace Volo.CmsKit.Pages;

// A database with a case-insensitive collation returns the stored row for any casing of the requested value.
public class StoredValueCacheKey_Tests : CmsKitApplicationTestBase
{
    private readonly IPageRepository _pages = Substitute.For<IPageRepository>();
    private readonly IBlogFeatureRepository _features = Substitute.For<IBlogFeatureRepository>();
    private readonly IBlogRepository _blogs = Substitute.For<IBlogRepository>();

    private PagePublicAppService CreatePageService()
    {
        return new PagePublicAppService(_pages, GetRequiredService<PageManager>(), GetRequiredService<IDistributedCache<PageCacheItem>>())
        {
            LazyServiceProvider = GetRequiredService<IAbpLazyServiceProvider>()
        };
    }

    private BlogFeatureAppService CreateFeatureService()
    {
        _blogs.ExistsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        return new BlogFeatureAppService(_features, GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>(), _blogs)
        {
            LazyServiceProvider = GetRequiredService<IAbpLazyServiceProvider>()
        };
    }

    [Fact]
    public async Task Pages_Should_Only_Be_Cached_Under_The_Stored_Slug()
    {
        var page = (Page)Activator.CreateInstance(typeof(Page), BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { Guid.NewGuid(), "About", "about", null, null, null, null, null, PageStatus.Publish }, null)!;
        _pages.FindBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(page);
        var cache = GetRequiredService<IDistributedCache<PageCacheItem>>();

        (await CreatePageService().FindBySlugAsync("ABOUT")).ShouldNotBeNull();
        (await cache.GetAsync(PageCacheItem.GetKey("ABOUT"))).ShouldBeNull();

        (await CreatePageService().FindBySlugAsync("about")).ShouldNotBeNull();
        (await cache.GetAsync(PageCacheItem.GetKey("about"))).ShouldNotBeNull();
    }

    [Fact]
    public async Task Blog_Features_Should_Only_Be_Cached_Under_The_Stored_Name()
    {
        var blogId = Guid.NewGuid();
        var feature = new BlogFeature(blogId, "CmsKit.Comments", false);
        EntityHelper.TrySetId(feature, Guid.NewGuid);
        _features.FindAsync(blogId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(feature);
        var cache = GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>();

        (await CreateFeatureService().GetOrDefaultAsync(blogId, "CMSKIT.COMMENTS")).IsEnabled.ShouldBeFalse();
        (await cache.GetAsync(new BlogFeatureCacheKey(blogId, "CMSKIT.COMMENTS"))).ShouldBeNull();

        (await CreateFeatureService().GetOrDefaultAsync(blogId, "CmsKit.Comments")).IsEnabled.ShouldBeFalse();
        (await cache.GetAsync(new BlogFeatureCacheKey(blogId, "CmsKit.Comments"))).ShouldNotBeNull();
    }

    [Fact]
    public async Task Pages_Cached_Under_Another_Spelling_Should_Not_Be_Returned()
    {
        // Written by an earlier version, which cached the page under the requested spelling.
        await GetRequiredService<IDistributedCache<PageCacheItem>>()
            .SetAsync(PageCacheItem.GetKey("ABOUT"), new PageCacheItem { Id = Guid.NewGuid(), Slug = "about", Title = "About" });

        (await CreatePageService().FindBySlugAsync("ABOUT")).ShouldBeNull();
        (await GetRequiredService<IDistributedCache<PageCacheItem>>().GetAsync(PageCacheItem.GetKey("ABOUT"))).ShouldBeNull();
    }

    [Fact]
    public async Task Requesting_The_Reserved_Home_Page_Slug_Should_Keep_The_Home_Page_Cache()
    {
        var cache = GetRequiredService<IDistributedCache<PageCacheItem>>();
        var homeKey = PageCacheItem.GetKey(PageConsts.DefaultHomePageCacheKey);
        await cache.SetAsync(homeKey, new PageCacheItem { Id = Guid.NewGuid(), Slug = "home", Title = "Home" });

        await CreatePageService().FindBySlugAsync(PageConsts.DefaultHomePageCacheKey);

        (await cache.GetAsync(homeKey)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Blog_Features_Cached_Under_Another_Spelling_Should_Not_Be_Returned()
    {
        var blogId = Guid.NewGuid();
        var feature = new BlogFeature(blogId, "CmsKit.Comments", false);
        EntityHelper.TrySetId(feature, Guid.NewGuid);
        _features.FindAsync(blogId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(feature);
        await GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>()
            .SetAsync(new BlogFeatureCacheKey(blogId, "CMSKIT.COMMENTS"), new BlogFeatureCacheItem { Id = Guid.NewGuid(), FeatureName = "CmsKit.Comments", IsEnabled = true });

        (await CreateFeatureService().GetOrDefaultAsync(blogId, "CMSKIT.COMMENTS")).IsEnabled.ShouldBeFalse();
        (await GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>()
            .GetAsync(new BlogFeatureCacheKey(blogId, "CMSKIT.COMMENTS"))).ShouldBeNull();
    }

    [Fact]
    public async Task Default_Blog_Features_Cached_By_Earlier_Versions_Should_Not_Be_Returned()
    {
        var blogId = Guid.NewGuid();
        var feature = new BlogFeature(blogId, "CmsKit.Comments", false);
        EntityHelper.TrySetId(feature, Guid.NewGuid);
        _features.FindAsync(blogId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(feature);
        // Earlier versions cached the default value, which has no id, under the requested spelling.
        await GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>()
            .SetAsync(new BlogFeatureCacheKey(blogId, "CMSKIT.COMMENTS"), new BlogFeatureCacheItem { FeatureName = "CMSKIT.COMMENTS", IsEnabled = true });

        (await CreateFeatureService().GetOrDefaultAsync(blogId, "CMSKIT.COMMENTS")).IsEnabled.ShouldBeFalse();
        (await GetRequiredService<IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey>>()
            .GetAsync(new BlogFeatureCacheKey(blogId, "CMSKIT.COMMENTS"))).ShouldBeNull();
    }
}
