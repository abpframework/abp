using Microsoft.Extensions.Caching.Distributed;
using System;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.GlobalFeatures;
using Volo.CmsKit.GlobalFeatures;

namespace Volo.CmsKit.Blogs;

[RequiresGlobalFeature(typeof(BlogsFeature))]
public class BlogFeatureAppService : CmsKitAppServiceBase, IBlogFeatureAppService
{
    protected virtual IBlogFeatureRepository BlogFeatureRepository { get; }

    protected virtual IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey> Cache { get; }

    protected virtual IBlogRepository BlogRepository { get; }

    public BlogFeatureAppService(
        IBlogFeatureRepository blogFeatureRepository,
        IDistributedCache<BlogFeatureCacheItem, BlogFeatureCacheKey> blogFeatureCacheManager,
        IBlogRepository blogRepository)
    {
        BlogFeatureRepository = blogFeatureRepository;
        Cache = blogFeatureCacheManager;
        BlogRepository = blogRepository;
    }

    public virtual async Task<BlogFeatureDto> GetOrDefaultAsync(Guid blogId, string featureName)
    {
        var key = new BlogFeatureCacheKey(blogId, featureName);
        var cacheItem = await Cache.GetAsync(key);
        // Earlier versions also cached default values and other spellings of a name, which are never invalidated.
        if (cacheItem != null && (cacheItem.Id == Guid.Empty || !string.Equals(cacheItem.FeatureName, featureName, StringComparison.Ordinal)))
        {
            await Cache.RemoveAsync(key);
            cacheItem = null;
        }

        if (cacheItem == null)
        {
            cacheItem = await GetOrDefaultFromRepositoryAsync(blogId, featureName);
            // The database may match other spellings of the name; only the stored name is invalidated when the feature changes.
            if (cacheItem.Id != Guid.Empty && string.Equals(cacheItem.FeatureName, featureName, StringComparison.Ordinal))
            {
                await Cache.SetAsync(key, cacheItem);
            }
        }

        return ObjectMapper.Map<BlogFeatureCacheItem, BlogFeatureDto>(cacheItem);
    }

    protected virtual async Task<BlogFeatureCacheItem> GetOrDefaultFromRepositoryAsync(Guid blogId, string featureName)
    {
        // Blog features are not multi-tenant, so they are only read for the blogs of the current tenant.
        var feature = await BlogRepository.ExistsAsync(blogId)
            ? await BlogFeatureRepository.FindAsync(blogId, featureName)
            : null;
        var blogFeature = feature ?? new BlogFeature(blogId, featureName);

        return ObjectMapper.Map<BlogFeature, BlogFeatureCacheItem>(blogFeature);
    }
}
