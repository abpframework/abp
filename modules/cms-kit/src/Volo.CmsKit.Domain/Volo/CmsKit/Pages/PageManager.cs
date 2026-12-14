using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace Volo.CmsKit.Pages;

public class PageManager : DomainService
{
    protected IPageRepository PageRepository { get; }

    public PageManager(IPageRepository pageRepository)
    {
        PageRepository = pageRepository;
    }

    public virtual async Task<Page> CreateAsync(
        [NotNull] string title,
        [NotNull] string slug,
        [CanBeNull] string content = null,
        [CanBeNull] string script = null,
        [CanBeNull] string style = null,
        [CanBeNull] string layoutName = null,
        PageStatus status = PageStatus.Draft)
    {
        Check.NotNullOrEmpty(title, nameof(title));
        Check.NotNullOrEmpty(slug, nameof(slug));

        await CheckPageSlugAsync(slug);

        return new Page(
            GuidGenerator.Create(),
            title,
            slug,
            content,
            script,
            style,
            layoutName,
            CurrentTenant.Id,
            status);
    }

    public virtual async Task SetSlugAsync(Page page, [NotNull] string newSlug)
    {
        Check.NotNullOrEmpty(newSlug, nameof(newSlug));

        if (page.Slug != SlugNormalizer.Normalize(newSlug))
        {
            await CheckPageSlugAsync(newSlug);
            page.SetSlug(newSlug);
        }
    }

    public virtual Task SetStatusAsync(Page page, PageStatus status)
    {
        page.SetStatus(status);
        return Task.CompletedTask;
    }

    public virtual async Task SetHomePageAsync(Page page)
    {
        var homePage = await GetHomePageAsync();

        if (!page.IsHomePage)
        {
            if (homePage != null)
            {
                homePage.SetIsHomePage(false);
                await PageRepository.UpdateAsync(homePage);
            }

            homePage = await PageRepository.GetAsync(page.Id);
        }

        homePage.SetIsHomePage(!page.IsHomePage);
        await PageRepository.UpdateAsync(homePage);
    }

    public virtual async Task<Page> GetHomePageAsync()
    {
        var currentHomePages = await PageRepository.GetListOfHomePagesAsync();

        if (currentHomePages.Count > 1)
        {
            throw new BusinessException("There can be only one home page.");
        }

        return currentHomePages.FirstOrDefault();
    }

    protected virtual async Task CheckPageSlugAsync(string slug)
    {
        var normalizedSlug = SlugNormalizer.Normalize(slug);

        if (await PageRepository.ExistsAsync(normalizedSlug))
        {
            throw new PageSlugAlreadyExistsException(normalizedSlug);
        }
    }
}
