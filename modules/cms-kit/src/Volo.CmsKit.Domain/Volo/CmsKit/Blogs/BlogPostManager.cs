using JetBrains.Annotations;
using System;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Services;
using Volo.CmsKit.Comments;
using Volo.CmsKit.Users;

namespace Volo.CmsKit.Blogs;

public class BlogPostManager : DomainService
{
    protected IBlogPostRepository BlogPostRepository { get; }
    protected IBlogRepository BlogRepository { get; }
    protected ICommentRepository CommentRepository { get; }
    protected IDefaultBlogFeatureProvider BlogFeatureProvider { get; }


    public BlogPostManager(
        IBlogPostRepository blogPostRepository,
        IBlogRepository blogRepository,
        IDefaultBlogFeatureProvider blogFeatureProvider, 
        ICommentRepository commentRepository)
    {
        BlogPostRepository = blogPostRepository;
        BlogRepository = blogRepository;
        BlogFeatureProvider = blogFeatureProvider;
        CommentRepository = commentRepository;
    }

    public virtual async Task<BlogPost> CreateAsync(
        [NotNull] CmsUser author,
        [NotNull] Blog blog,
        [NotNull] string title,
        [NotNull] string slug,
        [NotNull] BlogPostStatus status,
        [CanBeNull] string shortDescription = null,
        [CanBeNull] string content = null,
        [CanBeNull] Guid? coverImageMediaId = null)
    {
        Check.NotNull(author, nameof(author));
        Check.NotNull(blog, nameof(blog));
        Check.NotNullOrEmpty(title, nameof(title));
        Check.NotNullOrEmpty(slug, nameof(slug));

        var blogPost = new BlogPost(
            GuidGenerator.Create(),
            blog.Id,
            author.Id,
            title,
            slug,
            shortDescription,
            content,
            coverImageMediaId,
            CurrentTenant.Id,
            status
        );
        
        await CheckSlugExistenceAsync(blog.Id, blogPost.Slug);

        return blogPost;
    }

    public virtual async Task SetSlugUrlAsync(BlogPost blogPost, [NotNull] string newSlug)
    {
        Check.NotNullOrWhiteSpace(newSlug, nameof(newSlug));

        await CheckSlugExistenceAsync(blogPost.BlogId, newSlug);

        blogPost.SetSlug(newSlug);
    }
    
    public virtual async Task DeleteAsync(Guid blogId)
    {
        var blogPost = await BlogPostRepository.FindAsync(blogId);
        if (blogPost == null)
        {
            return;
        }

        // Comments first, so a retry can still find the blog post if deleting it fails.
        await CommentRepository.DeleteByEntityTypeAndIdAsync(BlogPostConsts.EntityType, blogPost.Id.ToString());
        await BlogPostRepository.DeleteAsync(blogPost);
    }

    protected virtual async Task CheckSlugExistenceAsync(Guid blogId, string slug)
    {
        if (await BlogPostRepository.SlugExistsAsync(blogId, slug))
        {
            throw new BlogPostSlugAlreadyExistException(blogId, slug);
        }
    }

    protected virtual async Task CheckBlogExistenceAsync(Guid blogId)
    {
        if (!await BlogRepository.ExistsAsync(blogId))
        {
            throw new EntityNotFoundException(typeof(Blog), blogId);
        }
    }
}
