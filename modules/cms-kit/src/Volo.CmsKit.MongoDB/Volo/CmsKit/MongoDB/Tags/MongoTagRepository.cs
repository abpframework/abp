using JetBrains.Annotations;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.GlobalFeatures;
using Volo.Abp.Domain.Repositories.MongoDB;
using Volo.Abp.MongoDB;
using Volo.CmsKit.Blogs;
using Volo.CmsKit.GlobalFeatures;
using Volo.CmsKit.Tags;
using Tag = Volo.CmsKit.Tags.Tag;

namespace Volo.CmsKit.MongoDB.Tags;

public class MongoTagRepository : MongoDbRepository<ICmsKitMongoDbContext, Volo.CmsKit.Tags.Tag, Guid>, ITagRepository
{
    public MongoTagRepository(IMongoDbContextProvider<ICmsKitMongoDbContext> dbContextProvider) : base(dbContextProvider)
    {
    }

    public virtual async Task<bool> AnyAsync(
        [NotNull] string entityType,
        [NotNull] string name,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrEmpty(entityType, nameof(entityType));
        Check.NotNullOrEmpty(name, nameof(name));

        return await (await GetQueryableAsync(cancellationToken))
                .AnyAsync(x =>
                        x.EntityType == entityType &&
                        x.Name == name,
                    GetCancellationToken(cancellationToken));
    }

    public Task<Tag> GetAsync(
        [NotNull] string entityType,
        [NotNull] string name,
        CancellationToken cancellationToken = default)
    {
        return GetAsync(x =>
            x.EntityType == entityType &&
            x.Name == name,
           cancellationToken: GetCancellationToken(cancellationToken));
    }

    public Task<Tag> FindAsync(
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

        var entityTagIds = await (await GetQueryableAsync<EntityTag>(cancellationToken))
            .Where(q => q.EntityId == entityId)
            .Select(q => q.TagId)
            .ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));

        var query = (await GetQueryableAsync(cancellationToken))
                        .Where(x =>
                            x.EntityType == entityType &&
                            entityTagIds.Contains(x.Id));

        var result = await query.ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));
        return result;
    }

    
    protected virtual int PopularBlogPostTagBatchSize => 1000;

    public virtual async Task<List<PopularTag>> GetPopularTagsAsync(string entityType, int maxCount, CancellationToken cancellationToken = default)
    {
        // Popular tags are public, so only the tags of existing published blog posts are counted.
        var isBlogPost = string.Equals(entityType, BlogPostConsts.EntityType, StringComparison.InvariantCultureIgnoreCase);
        // Without the blogs feature, the visibility of retained blog posts cannot be checked.
        if (isBlogPost && !GlobalFeatureManager.Instance.IsEnabled<BlogsFeature>())
        {
            return new List<PopularTag>();
        }

        var tags = await (await GetQueryableAsync(cancellationToken))
            .Where(x => x.EntityType == entityType)
            .Select(x => new { x.Id, x.Name })
            .ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));

        var tagIds = tags.Select(x => x.Id).ToList();

        var entityTags = await GetQueryableAsync<EntityTag>(cancellationToken);
        if (isBlogPost)
        {
            // The relations are read in batches, so only the counts per tag are kept in memory.
            var counts = new Dictionary<Guid, int>();
            for (var skipCount = 0; ; skipCount += PopularBlogPostTagBatchSize)
            {
                var relations = await entityTags
                    .Where(x => tagIds.Contains(x.TagId))
                    .OrderBy(x => x.TagId)
                    .ThenBy(x => x.EntityId)
                    .Skip(skipCount)
                    .Take(PopularBlogPostTagBatchSize)
                    .Select(x => new { x.TagId, x.EntityId })
                    .ToListAsync(GetCancellationToken(cancellationToken));

                // Entity ids are stored as given, so they are parsed instead of being compared as strings.
                var postIds = relations.Select(x => Guid.TryParse(x.EntityId, out var id) ? id : (Guid?)null)
                    .Where(x => x.HasValue)
                    .Select(x => x!.Value)
                    .Distinct()
                    .ToList();
                // Deleted posts are excluded explicitly, as callers may disable the soft delete filter.
                var publishedPostIds = new HashSet<Guid>(await (await GetQueryableAsync<BlogPost>(cancellationToken))
                    .Where(x => postIds.Contains(x.Id) && !x.IsDeleted && x.Status == BlogPostStatus.Published)
                    .Select(x => x.Id)
                    .ToListAsync(GetCancellationToken(cancellationToken)));

                foreach (var relation in relations.Where(x => Guid.TryParse(x.EntityId, out var postId) && publishedPostIds.Contains(postId)))
                {
                    counts[relation.TagId] = counts.GetOrDefault(relation.TagId) + 1;
                }

                if (relations.Count < PopularBlogPostTagBatchSize)
                {
                    break;
                }
            }

            var names = tags.ToDictionary(x => x.Id, x => x.Name);
            return counts
                .Where(x => names.ContainsKey(x.Key))
                .OrderByDescending(x => x.Value)
                .Take(maxCount)
                .Select(x => new PopularTag(x.Key, names[x.Key], x.Value))
                .ToList();
        }

        var entityTagCounts = await entityTags
            .Where(q => tagIds.Contains(q.TagId))
            .GroupBy(q => q.TagId)
            .Select(q => new { TagId = q.Key, Count = q.Count() })
            .OrderByDescending(q => q.Count)
            .Take(maxCount)
            .ToListAsync(cancellationToken: GetCancellationToken(cancellationToken));

        return (from entityTagId in entityTagCounts
            let tag = tags.FirstOrDefault(x => x.Id == entityTagId.TagId)
            where tag != null
            select new PopularTag(tag.Id, tag.Name, entityTagId.Count)).ToList();
    }


    public virtual async Task<List<Tag>> GetListAsync(string filter, 
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        string sorting = null,
        CancellationToken cancellationToken = default)
    {
        return await (await GetQueryableByFilterAsync(filter, cancellationToken))
            .OrderBy(sorting.IsNullOrEmpty() ? $"{nameof(Tag.CreationTime)}" : sorting)
            .PageBy(skipCount, maxResultCount)
            .ToListAsync(GetCancellationToken(cancellationToken));
    }

    public virtual async Task<int> GetCountAsync(string filter, CancellationToken cancellationToken = default)
    {
        return await (await GetQueryableByFilterAsync(filter, cancellationToken)).CountAsync(GetCancellationToken(cancellationToken));
    }

    private async Task<IQueryable<Tag>> GetQueryableByFilterAsync(string filter, CancellationToken cancellationToken = default)
    {
        var mongoQueryable = await GetQueryableAsync(cancellationToken: cancellationToken);

        if (!filter.IsNullOrWhiteSpace())
        {
            mongoQueryable = mongoQueryable.Where(x =>
                    x.Name.ToLower().Contains(filter.ToLower()) ||
                    x.EntityType.ToLower().Contains(filter));
        }

        return mongoQueryable;
    }
}
