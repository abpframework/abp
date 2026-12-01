using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Volo.Docs.Documents;
using Volo.Docs.FileSystem.Documents;
using Volo.Docs.Language;
using Volo.Docs.Projects;
using Xunit;

namespace Volo.Docs;

public class ReplacedDocumentSource_Http_Tests : AbpWebApplicationFactoryIntegratedTest<DocsWebTestProgram>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseContentRoot(AppContext.BaseDirectory);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        services.AddTransient<VersionedLanguagesDocumentSource>();
        services.Configure<DocumentSourceOptions>(options => options.Sources[FileSystemDocumentSource.Type] = typeof(VersionedLanguagesDocumentSource));
    }

    [Fact]
    public async Task Replaced_File_System_Source_Should_Keep_Languages_Per_Version()
    {
        (await Client.GetFromJsonAsync<LanguageConfig>("/api/docs/projects/product/2.0.0/languageList"))!.Languages.Count.ShouldBe(1);
        (await Client.GetFromJsonAsync<LanguageConfig>("/api/docs/projects/product/3.0.0/languageList"))!.Languages.Count.ShouldBe(2);
    }

    public class VersionedLanguagesDocumentSource : FileSystemDocumentSource, IDocumentSource
    {
        Task<LanguageConfig> IDocumentSource.GetLanguageListAsync(Project project, string version)
        {
            var languages = new List<LanguageConfigElement> { new() { Code = "en", DisplayName = "English", IsDefault = true } };
            if (version == "3.0.0")
            {
                languages.Add(new LanguageConfigElement { Code = "tr", DisplayName = "Türkçe" });
            }

            return Task.FromResult(new LanguageConfig { Languages = languages });
        }
    }
}
