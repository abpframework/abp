using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Caching.Distributed;
using Volo.Abp.Caching;
using Volo.Abp.Features;
using Volo.Abp.GlobalFeatures;
using Volo.CmsKit.Contents;
using Volo.CmsKit.Features;
using Volo.CmsKit.GlobalFeatures;
using Volo.CmsKit.Pages;

namespace Volo.CmsKit.Public.Pages;

[RequiresFeature(CmsKitFeatures.PageEnable)]
[RequiresGlobalFeature(typeof(PagesFeature))]
public class PagePublicAppService : CmsKitPublicAppServiceBase, IPagePublicAppService
{
    protected IPageRepository PageRepository { get; }
    protected PageManager PageManager { get; }

    protected IDistributedCache<PageCacheItem> PageCache { get; }

    public PagePublicAppService(
        IPageRepository pageRepository,
        PageManager pageManager,
        IDistributedCache<PageCacheItem> pageCache)
    {
        PageRepository = pageRepository;
        PageManager = pageManager;
        PageCache = pageCache;
    }

    public virtual async Task<PageDto> FindBySlugAsync(string slug)
    {
        var cachedPage = await FindAndCacheBySlugAsync(slug);

        if (cachedPage == null)
        {
            return null;
        }

        return ObjectMapper.Map<PageCacheItem, PageDto>(cachedPage);
    }

    public virtual async Task<PageDto> FindDefaultHomePageAsync()
    {
        var pageCacheItem = await PageCache.GetAsync(PageCacheItem.GetKey(PageConsts.DefaultHomePageCacheKey));
        if (pageCacheItem is null)
        {
            var page = await PageManager.GetHomePageAsync();
            if (page is null)
            {
                return null;
            }

            // Only return published home page
            if (page.Status != PageStatus.Publish)
            {
                return null;
            }

            pageCacheItem = ObjectMapper.Map<Page, PageCacheItem>(page);

            await PageCache.SetAsync(PageCacheItem.GetKey(PageConsts.DefaultHomePageCacheKey), pageCacheItem,
                new DistributedCacheEntryOptions { AbsoluteExpiration = DateTimeOffset.Now.AddHours(1) });
        }

        return ObjectMapper.Map<PageCacheItem, PageDto>(pageCacheItem);
    }

    public virtual async Task<bool> DoesSlugExistAsync([NotNull] string slug)
    {
        var cached = await FindAndCacheBySlugAsync(slug);

        return cached != null;
    }

    internal virtual async Task<PageCacheItem> FindAndCacheBySlugAsync(string slug)
    {
        var key = PageCacheItem.GetKey(slug);
        var pageCacheItem = await PageCache.GetAsync(key);
        // Earlier versions also cached other spellings of a slug, which are never invalidated.
        if (pageCacheItem != null)
        {
            if (string.Equals(pageCacheItem.Slug, slug, StringComparison.Ordinal))
            {
                return pageCacheItem;
            }

            // The home page is cached under a reserved key that a slug can also produce, so only other entries are removed.
            if (key != PageCacheItem.GetKey(PageConsts.DefaultHomePageCacheKey))
            {
                await PageCache.RemoveAsync(key);
            }
        }

        var page = await PageRepository.FindBySlugAsync(slug);
        if (page == null || page.Status != PageStatus.Publish)
        {
            return null;
        }

        pageCacheItem = ObjectMapper.Map<Page, PageCacheItem>(page);

        // The database may match other spellings of the slug; only the stored slug is invalidated when the page changes.
        if (string.Equals(page.Slug, slug, StringComparison.Ordinal))
        {
            await PageCache.SetAsync(key, pageCacheItem);
        }

        return pageCacheItem;
    }
}
