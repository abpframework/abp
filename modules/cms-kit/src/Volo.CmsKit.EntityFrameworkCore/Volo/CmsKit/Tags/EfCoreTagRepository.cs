using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.GlobalFeatures;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.CmsKit.Blogs;
using Volo.CmsKit.GlobalFeatures;
using Volo.CmsKit.EntityFrameworkCore;

namespace Volo.CmsKit.Tags;

public class EfCoreTagRepository : EfCoreRepository<ICmsKitDbContext, Tag, Guid>, ITagRepository
{
    public EfCoreTagRepository(IDbContextProvider<ICmsKitDbContext> dbContextProvider) : base(dbContextProvider)
    {
    }

    public virtual async Task<bool> AnyAsync(
        [NotNull] string entityType,
        [NotNull] string name,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrEmpty(entityType, nameof(entityType));
        Check.NotNullOrEmpty(name, nameof(name));

        return await (await GetDbSetAsync()).AnyAsync(x =>
                x.EntityType == entityType &&
                x.Name == name,
            GetCancellationToken(cancellationToken));
    }

    public virtual Task<Tag> GetAsync(
        [NotNull] string entityType,
        [NotNull] string name,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrEmpty(entityType, nameof(entityType));
        Check.NotNullOrEmpty(name, nameof(name));

        return GetAsync(x =>
                x.EntityType == entityType &&
                x.Name == name,
            cancellationToken: GetCancellationToken(cancellationToken));
    }

    public virtual Task<Tag> FindAsync(
        [NotNull] string entityType,
        [NotNull] string name,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrEmpty(entityType, nameof(entityType));
        Check.NotNullOrEmpty(name, nameof(name));

        return FindAsync(x =>
                x.EntityType == entityType &&
                x.Name == name,
            cancellationToken: GetCancellationToken(cancellationToken));
    }

    public virtual async Task<List<Tag>> GetAllRelatedTagsAsync(
        [NotNull] string entityType,
        [NotNull] string entityId,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrEmpty(entityType, nameof(entityType));
        Check.NotNullOrEmpty(entityId, nameof(entityId));

        var entityTagIds = await (await GetDbContextAsync()).Set<EntityTag>()
            .Where(q => q.EntityId == entityId)
            .Select(q => q.TagId)
            .ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));

        var query = (await GetDbSetAsync())
            .Where(x => x.EntityType == entityType &&
                        entityTagIds.Contains(x.Id));

        return await query.ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));
    }
    
    public virtual async Task<List<PopularTag>> GetPopularTagsAsync(
        [NotNull] string entityType, 
        int maxCount, 
        CancellationToken cancellationToken = default)
    {
        // Popular tags are public, so only the tags of existing published blog posts are counted.
        if (string.Equals(entityType, BlogPostConsts.EntityType, StringComparison.InvariantCultureIgnoreCase))
        {
            // Without the blogs feature, the visibility of retained blog posts cannot be checked.
            if (!GlobalFeatureManager.Instance.IsEnabled<BlogsFeature>())
            {
                return new List<PopularTag>();
            }

            // The relations are read in batches, so only the counts per tag are kept in memory.
            var counts = new Dictionary<Guid, int>();
            for (var skipCount = 0; ; skipCount += PopularBlogPostTagBatchSize)
            {
                var relations = await (from tag in await GetDbSetAsync()
                        join entityTag in (await GetDbContextAsync()).Set<EntityTag>() on tag.Id equals entityTag.TagId
                        where tag.EntityType == entityType
                        orderby entityTag.TagId, entityTag.EntityId
                        select new { entityTag.TagId, entityTag.EntityId })
                    .Skip(skipCount)
                    .Take(PopularBlogPostTagBatchSize)
                    .ToListAsync(GetCancellationToken(cancellationToken));

                var publishedPostIds = await GetPublishedBlogPostIdsAsync(relations.Select(x => x.EntityId), cancellationToken);
                foreach (var relation in relations.Where(x => Guid.TryParse(x.EntityId, out var postId) && publishedPostIds.Contains(postId)))
                {
                    counts[relation.TagId] = counts.GetOrDefault(relation.TagId) + 1;
                }

                if (relations.Count < PopularBlogPostTagBatchSize)
                {
                    break;
                }
            }

            var popularCounts = counts.OrderByDescending(x => x.Value).Take(maxCount).ToList();
            var popularTagIds = popularCounts.Select(x => x.Key).ToList();
            var names = await (await GetDbSetAsync())
                .Where(x => popularTagIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name })
                .ToDictionaryAsync(x => x.Id, x => x.Name, GetCancellationToken(cancellationToken));

            return popularCounts
                .Where(x => names.ContainsKey(x.Key))
                .Select(x => new PopularTag(x.Key, names[x.Key], x.Value))
                .ToList();
        }

        return await (from tag in await GetDbSetAsync()
                join entityTag in (await GetDbContextAsync()).Set<EntityTag>() on tag.Id equals entityTag.TagId
                where tag.EntityType == entityType
                group tag by tag.Id
                into g
                orderby g.Count() descending
                select new PopularTag(g.Key, g.First().Name, g.Count()))
            .Take(maxCount)
            .ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));
    }
    
    // Entity ids are stored as given, so they are parsed instead of being compared as strings.
    protected virtual int PopularBlogPostTagBatchSize => 1000;

    protected virtual async Task<HashSet<Guid>> GetPublishedBlogPostIdsAsync(IEnumerable<string> entityIds, CancellationToken cancellationToken)
    {
        var postIds = entityIds.Select(x => Guid.TryParse(x, out var id) ? id : (Guid?)null)
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        return (await (await GetDbContextAsync()).Set<BlogPost>()
                // Deleted posts are excluded explicitly, as callers may disable the soft delete filter.
                .Where(x => postIds.Contains(x.Id) && !x.IsDeleted && x.Status == BlogPostStatus.Published)
                .Select(x => x.Id)
                .ToListAsync(GetCancellationToken(cancellationToken)))
            .ToHashSet();
    }

    public virtual async Task<List<Tag>> GetListAsync(
        string filter, 
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        string sorting = null,
        CancellationToken cancellationToken = default)
    {
        return await (await GetQueryableByFilterAsync(filter))
            .OrderBy(sorting.IsNullOrEmpty() ? $"{nameof(Tag.CreationTime)}" : sorting)
            .PageBy(skipCount, maxResultCount).ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<int> GetCountAsync(string filter, CancellationToken cancellationToken = default)
    {
        return await (await GetQueryableByFilterAsync(filter)).CountAsync(GetCancellationToken(cancellationToken));
    }

    private async Task<IQueryable<Tag>> GetQueryableByFilterAsync(string filter)
    {
        return (await GetQueryableAsync())
            .WhereIf(
                !filter.IsNullOrEmpty(),
                x =>
                    x.Name.ToLower().Contains(filter.ToLower()) ||
                    x.EntityType.ToLower().Contains(filter.ToLower()));
    }
}
