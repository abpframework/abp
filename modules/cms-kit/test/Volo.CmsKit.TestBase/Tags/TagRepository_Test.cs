using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Modularity;
using Volo.CmsKit.Blogs;
using Xunit;

namespace Volo.CmsKit.Tags;

public abstract class TagRepository_Test<TStartupModule> : CmsKitTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly CmsKitTestData _cmsKitTestData;
    private readonly ITagRepository _tagRepository;

    protected TagRepository_Test()
    {
        _cmsKitTestData = GetRequiredService<CmsKitTestData>();
        _tagRepository = GetRequiredService<ITagRepository>();
    }

    [Theory]
    [InlineData("Lyrics", "Imagine Dragons")]
    [InlineData("Lyrics", "Music")]
    [InlineData("LyricsAlso", "Imagine Dragons")]
    [InlineData("LyricsAlso", "Music")]
    [InlineData("LyricsAlso", "Most Loved Part")]
    public async Task ShouldGetAsync(string entityType, string name)
    {
        var tag = await _tagRepository.GetAsync(entityType, name);

        tag.ShouldNotBeNull();
    }

    [Fact]
    public async Task ShouldNotGetAsync()
    {
        Should.Throw<EntityNotFoundException>(
            async () => await _tagRepository.GetAsync("not_exist_entity", Guid.NewGuid().ToString())
        );
    }

    [Theory]
    [InlineData("Lyrics", "Imagine Dragons")]
    [InlineData("Lyrics", "Music")]
    [InlineData("LyricsAlso", "Imagine Dragons")]
    [InlineData("LyricsAlso", "Music")]
    [InlineData("LyricsAlso", "Most Loved Part")]
    public async Task ShouldExistAsync(string entityType, string name)
    {
        var tag = await _tagRepository.AnyAsync(entityType, name);

        tag.ShouldBeTrue();
    }

    [Fact]
    public async Task ShouldNotExistAsync()
    {
        var tag = await _tagRepository.AnyAsync("not_exist_entity", Guid.NewGuid().ToString());

        tag.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Lyrics", "Imagine Dragons")]
    [InlineData("Lyrics", "Music")]
    [InlineData("LyricsAlso", "Imagine Dragons")]
    [InlineData("LyricsAlso", "Music")]
    [InlineData("LyricsAlso", "Most Loved Part")]
    public async Task ShouldFindAsync(string entityType, string name)
    {
        var tag = await _tagRepository.FindAsync(entityType, name);

        tag.ShouldNotBeNull();
    }

    [Fact]
    public async Task ShouldNotFindAsync()
    {
        var tag = await _tagRepository.FindAsync("not_exist_entity", Guid.NewGuid().ToString());

        tag.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Get_Related_Tags()
    {
        var content_1_tags = await _tagRepository.GetAllRelatedTagsAsync(_cmsKitTestData.Content_1_EntityType, _cmsKitTestData.EntityId1);

        content_1_tags.Count.ShouldBe(_cmsKitTestData.Content_1_Tags.Length);

        foreach (var tag in content_1_tags)
        {
            _cmsKitTestData.Content_1_Tags.Contains(tag.Name).ShouldBeTrue();
        }

        var content_2_tags = await _tagRepository.GetAllRelatedTagsAsync(_cmsKitTestData.Content_2_EntityType, _cmsKitTestData.EntityId2);

        content_2_tags.Count.ShouldBe(_cmsKitTestData.Content_2_Tags.Length);

        foreach (var tag in content_2_tags)
        {
            _cmsKitTestData.Content_2_Tags.Contains(tag.Name).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Should_Not_Get_Related_Tags()
    {
        var tags = await _tagRepository.GetAllRelatedTagsAsync("not_exist_entity", Guid.NewGuid().ToString());

        tags.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Should_GetList_With_Filter()
    {
        var tags = await _tagRepository.GetListAsync(_cmsKitTestData.TagName_1);

        tags.ShouldNotBeNull();
        tags.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Should_GetCount_With_Filter()
    {
        var count = await _tagRepository.GetCountAsync(_cmsKitTestData.TagName_1);

        count.ShouldBe(1);
    }
    
    [Fact]
    public async Task Popular_Blog_Post_Tags_Should_Only_Count_Published_Posts()
    {
        var data = _cmsKitTestData;
        var entityTags = GetRequiredService<IEntityTagRepository>();
        var posts = GetRequiredService<IBlogPostRepository>();
        async Task TagAsync(Guid postId, string name)
        {
            var tag = await _tagRepository.InsertAsync(new Tag(Guid.NewGuid(), BlogPostConsts.EntityType, name));
            await entityTags.InsertAsync(new EntityTag(tag.Id, postId.ToString()));
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var author = await GetRequiredService<Volo.CmsKit.Users.ICmsUserRepository>().GetAsync(data.User1Id);
            var blog = await GetRequiredService<IBlogRepository>().GetAsync(data.Blog_Id);
            var draft = await posts.InsertAsync(await GetRequiredService<BlogPostManager>()
                .CreateAsync(author, blog, "Draft", "draft-post", BlogPostStatus.Draft));
            await TagAsync(data.BlogPost_1_Id, "published-tag");
            await TagAsync(draft.Id, "draft-tag");
            await TagAsync(data.BlogPost_2_Id, "deleted-tag");
        });
        await WithUnitOfWorkAsync(() => posts.DeleteAsync(data.BlogPost_2_Id));

        var popularTags = await WithUnitOfWorkAsync(() => _tagRepository.GetPopularTagsAsync(BlogPostConsts.EntityType, 10));

        popularTags.Select(x => x.Name).ShouldContain("published-tag");
        popularTags.Select(x => x.Name).ShouldNotContain("draft-tag");
        popularTags.Select(x => x.Name).ShouldNotContain("deleted-tag");
    }

    [Fact]
    public async Task Popular_Blog_Post_Tags_Should_Match_Stored_Ids_Of_Published_Posts()
    {
        var data = _cmsKitTestData;
        var entityTags = GetRequiredService<IEntityTagRepository>();
        async Task TagAsync(string entityId, string name)
        {
            var tag = await _tagRepository.InsertAsync(new Tag(Guid.NewGuid(), BlogPostConsts.EntityType, name));
            await entityTags.InsertAsync(new EntityTag(tag.Id, entityId));
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var author = await GetRequiredService<Volo.CmsKit.Users.ICmsUserRepository>().GetAsync(data.User1Id);
            var blog = await GetRequiredService<IBlogRepository>().GetAsync(data.Blog_Id);
            var draft = await GetRequiredService<IBlogPostRepository>().InsertAsync(await GetRequiredService<BlogPostManager>()
                .CreateAsync(author, blog, "Draft", "draft-post-n", BlogPostStatus.Draft));
            await TagAsync(data.BlogPost_1_Id.ToString("N").ToUpperInvariant(), "published-n-tag");
            await TagAsync(draft.Id.ToString("N"), "draft-n-tag");
            await TagAsync(Guid.NewGuid().ToString(), "orphan-tag");
        });

        var popularTags = await WithUnitOfWorkAsync(() => _tagRepository.GetPopularTagsAsync(BlogPostConsts.EntityType, 10));

        popularTags.Select(x => x.Name).ShouldContain("published-n-tag");
        popularTags.Select(x => x.Name).ShouldNotContain("draft-n-tag");
        popularTags.Select(x => x.Name).ShouldNotContain("orphan-tag");
    }

    [Fact]
    public async Task Popular_Blog_Post_Tags_Should_Be_Counted_Across_Batches()
    {
        var data = _cmsKitTestData;
        await WithUnitOfWorkAsync(async () =>
        {
            var entityTags = GetRequiredService<IEntityTagRepository>();
            for (var i = 0; i < 1100; i++)
            {
                var tag = await _tagRepository.InsertAsync(new Tag(Guid.NewGuid(), BlogPostConsts.EntityType, "batch-tag-" + i));
                await entityTags.InsertAsync(new EntityTag(tag.Id, data.BlogPost_1_Id.ToString()));
            }

            var popular = await _tagRepository.InsertAsync(new Tag(Guid.NewGuid(), BlogPostConsts.EntityType, "batch-popular-tag"));
            await entityTags.InsertAsync(new EntityTag(popular.Id, data.BlogPost_1_Id.ToString()));
            await entityTags.InsertAsync(new EntityTag(popular.Id, data.BlogPost_2_Id.ToString()));
        });

        var popularTags = await WithUnitOfWorkAsync(() => _tagRepository.GetPopularTagsAsync(BlogPostConsts.EntityType, 5000));

        popularTags.Single(x => x.Name == "batch-popular-tag").Count.ShouldBe(2);
        popularTags.Count(x => x.Name.StartsWith("batch-tag-") && x.Count == 1).ShouldBe(1100);
        (await WithUnitOfWorkAsync(() => _tagRepository.GetPopularTagsAsync(BlogPostConsts.EntityType, 1)))
            .Single().Name.ShouldBe("batch-popular-tag");
    }

    [Fact]
    public async Task Popular_Blog_Post_Tags_Should_Not_Count_Deleted_Posts_When_The_Filter_Is_Disabled()
    {
        var data = _cmsKitTestData;
        await WithUnitOfWorkAsync(async () =>
        {
            var tag = await _tagRepository.InsertAsync(new Tag(Guid.NewGuid(), BlogPostConsts.EntityType, "deleted-post-tag"));
            await GetRequiredService<IEntityTagRepository>().InsertAsync(new EntityTag(tag.Id, data.BlogPost_2_Id.ToString()));
        });
        await WithUnitOfWorkAsync(() => GetRequiredService<IBlogPostRepository>().DeleteAsync(data.BlogPost_2_Id));

        System.Collections.Generic.List<PopularTag> popularTags;
        using (GetRequiredService<Volo.Abp.Data.IDataFilter>().Disable<Volo.Abp.ISoftDelete>())
        {
            popularTags = await WithUnitOfWorkAsync(() => _tagRepository.GetPopularTagsAsync(BlogPostConsts.EntityType, 10));
        }

        popularTags.Select(x => x.Name).ShouldNotContain("deleted-post-tag");
    }

    [Fact]
    public async Task Should_Get_Popular_Tags()
    {
        var popularTags = await _tagRepository.GetPopularTagsAsync(_cmsKitTestData.Content_1_EntityType, 2);

        popularTags.Count.ShouldBe(2);
        _cmsKitTestData.Content_1_Tags.Contains(popularTags[0].Name).ShouldBeTrue();
        _cmsKitTestData.Content_1_Tags.Contains(popularTags[1].Name).ShouldBeTrue();
    }
}
