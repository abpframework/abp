using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Features;
using Volo.Abp.GlobalFeatures;
using Volo.CmsKit.Blogs;
using Volo.CmsKit.Features;
using Volo.CmsKit.GlobalFeatures;
using Volo.CmsKit.Permissions;

namespace Volo.CmsKit.Admin.Blogs;

[RequiresFeature(CmsKitFeatures.BlogEnable)]
[RequiresGlobalFeature(typeof(BlogsFeature))]
[Authorize(CmsKitAdminPermissions.Blogs.Features)]
public class BlogFeatureAdminAppService : CmsKitAdminAppServiceBase, IBlogFeatureAdminAppService
{
    protected IBlogFeatureRepository BlogFeatureRepository { get; }

    protected BlogFeatureManager BlogFeatureManager { get; }

    protected IDistributedEventBus EventBus { get; }

    protected IBlogRepository BlogRepository { get; }

    public BlogFeatureAdminAppService(
        IBlogFeatureRepository blogFeatureRepository,
        BlogFeatureManager blogFeatureManager,
        IDistributedEventBus eventBus,
        IBlogRepository blogRepository)
    {
        BlogFeatureRepository = blogFeatureRepository;
        BlogFeatureManager = blogFeatureManager;
        EventBus = eventBus;
        BlogRepository = blogRepository;
    }

    public virtual async Task<List<BlogFeatureDto>> GetListAsync(Guid blogId)
    {
        await CheckBlogExistenceAsync(blogId);

        var blogFeatures = await BlogFeatureRepository.GetListAsync(blogId);

        return ObjectMapper.Map<List<BlogFeature>, List<BlogFeatureDto>>(blogFeatures);
    }

    public virtual async Task SetAsync(Guid blogId, BlogFeatureInputDto dto)
    {
        await CheckBlogExistenceAsync(blogId);

        await BlogFeatureManager.SetAsync(blogId, dto.FeatureName, dto.IsEnabled);
    }

    /// <summary>
    /// Blog features are not multi-tenant, so make sure the blog belongs to the current tenant.
    /// </summary>
    protected virtual async Task CheckBlogExistenceAsync(Guid blogId)
    {
        await BlogRepository.GetAsync(blogId);
    }
}
