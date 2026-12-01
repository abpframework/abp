using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Docs.Admin.Documents;
using Volo.Docs.Caching;
using Volo.Docs.Documents;
using Volo.Docs.Projects;
using Xunit;

namespace Volo.Docs;

public class ClearCacheFailure_Tests : DocsAdminApplicationTestBase
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        base.AfterAddApplication(services);
        services.Replace(ServiceDescriptor.Transient<ProjectLanguageCacheKeyProvider, FailingProjectLanguageCacheKeyProvider>());
    }

    [Fact]
    public async Task Other_Caches_Should_Be_Cleared_When_The_Language_Generation_Cannot_Be_Updated()
    {
        var project = await GetRequiredService<IProjectRepository>().GetAsync(GetRequiredService<DocsTestData>().ProjectId);
        var languageCache = GetRequiredService<IDistributedCache<LanguageConfig>>();
        var languageCacheKey = CacheKeyGenerator.GenerateProjectLanguageCacheKey(project);
        await languageCache.SetAsync(languageCacheKey, new LanguageConfig { Languages = new List<LanguageConfigElement>() });
        (await languageCache.GetAsync(languageCacheKey)).ShouldNotBeNull();

        (await Should.ThrowAsync<InvalidOperationException>(() =>
            GetRequiredService<IDocumentAdminAppService>().ClearCacheAsync(new ClearCacheInput { ProjectId = project.Id })))
            .Message.ShouldBe("The cache is not available.");

        (await languageCache.GetAsync(languageCacheKey)).ShouldBeNull();
    }

    public class FailingProjectLanguageCacheKeyProvider : ProjectLanguageCacheKeyProvider
    {
        public FailingProjectLanguageCacheKeyProvider(IDistributedCache<ProjectLanguageCacheGeneration> cache)
            : base(cache)
        {
        }

        public override Task InvalidateAsync(Project project)
        {
            throw new InvalidOperationException("The cache is not available.");
        }
    }
}
