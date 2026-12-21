using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Uow;
using Volo.Docs.Documents;
using Volo.Docs.Documents.FullSearch.Elastic;
using Volo.Docs.GitHub.Documents;
using Volo.Docs.Projects;
using Xunit;

namespace Volo.Docs
{
    public class DocumentAppService_Tests : DocsApplicationTestBase
    {
        protected override void AfterAddApplication(IServiceCollection services)
        {
            base.AfterAddApplication(services);

            var environment = Substitute.For<IHostEnvironment>();
            environment.EnvironmentName.Returns(Environments.Production);
            services.AddSingleton(environment);

            var search = Substitute.For<IDocumentFullSearch>();
            search.SearchAsync(default, default, default, default).ReturnsForAnyArgs(new EsDocumentResult
            {
                TotalCount = 2,
                EsDocuments = new List<EsDocument>
                {
                    new EsDocument { Name = "CLI.md", FileName = "CLI.md", Version = "2.0.0", LanguageCode = "en", Highlight = new List<string> { "cli" } },
                    new EsDocument { Name = "../../../secret.md", FileName = "secret.md", Version = "2.0.0", LanguageCode = "en", Highlight = new List<string> { "secret" } }
                }
            });
            services.AddSingleton(search);
        }

        [Fact]
        public async Task Should_Get_Urls()
        {
            var testData = GetRequiredService<DocsTestData>();
            var projectRepository = GetRequiredService<IProjectRepository>();
            var documentRepository = GetRequiredService<IDocumentRepository>();
            var repositoryManager = GetRequiredService<IGithubRepositoryManager>();
            repositoryManager.GetFileRawStringContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(call =>
                call.ArgAt<string>(0).Contains("/rel-8.1/")
                    ? Task.FromResult("{\"items\":[{\"text\":\"CLI\",\"path\":\"CLI.md\",\"items\":[{\"text\":\"New\",\"path\":\"CLI-New.md\"}]}]}")
                    : Task.FromException<string>(new HttpRequestException("Not found")));

            using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
            {
                var project = await projectRepository.GetAsync(testData.ProjectId);
                project.SetProperty("GithubVersionProviderSource", GithubVersionProviderSource.Branches);
                project.SetProperty("VersionBranchPrefix", "rel-");
                await projectRepository.UpdateAsync(project);
                foreach (var version in new[] { "rel-8.1", "rel-0.1" })
                {
                    foreach (var name in new[] { "CLI.md", "CLI-New.md", "Modules.md" })
                    {
                        await documentRepository.InsertAsync(new Document(Guid.NewGuid(), project.Id, name, version, "en", name, "content", "md",
                            "editLink", "rootUrl", "rawRootUrl", "", DateTime.Now, DateTime.Now, DateTime.Now));
                    }
                }
                await uow.CompleteAsync();
            }

            var documentAppService = GetRequiredService<IDocumentAppService>();

            var expected = new[] { "en/abp/8.1/CLI", "en/abp/8.1/CLI-New" };
            (await documentAppService.GetUrlsAsync("/docs/")).ShouldBe(expected.Select(x => "/docs/" + x), ignoreOrder: true);
            (await documentAppService.GetUrlsAsync("/other/")).ShouldBe(expected.Select(x => "/other/" + x), ignoreOrder: true);

            await repositoryManager.Received(1).GetFileRawStringContentAsync(Arg.Is<string>(x => x.Contains("/rel-8.1/")), Arg.Any<string>(), Arg.Any<string>());
            await repositoryManager.Received(1).GetFileRawStringContentAsync(Arg.Is<string>(x => x.Contains("/rel-0.1/")), Arg.Any<string>(), Arg.Any<string>());
            await repositoryManager.DidNotReceive().GetFileRawStringContentAsync(Arg.Is<string>(x => x.Contains("rel-rel-")), Arg.Any<string>(), Arg.Any<string>());
        }

        [Theory]
        [InlineData(false, "Cached")]
        [InlineData(true, "Cached")]
        [InlineData(false, "Fresh")]
        [InlineData(true, "Fresh")]
        [InlineData(false, "ExpiredRefresh")]
        [InlineData(true, "ExpiredRefresh")]
        [InlineData(false, "ExpiredFallback")]
        [InlineData(true, "ExpiredFallback")]
        [InlineData(false, "Development")]
        [InlineData(true, "Development")]
        public async Task Should_Not_Expose_Private_Project_Properties(bool defaultDocument, string retrievalMode)
        {
            const string token = "LOCAL_TEST_TOKEN_MARKER";
            const string userAgent = "LOCAL_TEST_USER_AGENT_MARKER";
            const string customSecret = "LOCAL_TEST_CUSTOM_SECRET_MARKER";
            var testData = GetRequiredService<DocsTestData>();
            var projectRepository = GetRequiredService<IProjectRepository>();
            var documentAppService = GetRequiredService<IDocumentAppService>();
            var repositoryManager = GetRequiredService<IGithubRepositoryManager>();
            var documentName = retrievalMode == "Fresh" ? "Uncached.md" : "CLI.md";

            if (retrievalMode == "Development")
            {
                GetRequiredService<IHostEnvironment>().EnvironmentName = Environments.Development;
            }

            using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
            {
                var project = await projectRepository.GetAsync(testData.ProjectId);
                project.SetProperty("GitHubAccessToken", token);
                project.SetProperty("GitHubUserAgent", userAgent);
                project.SetProperty("CustomSecret", customSecret);
                project.SetProperty("GithubVersionProviderSource", GithubVersionProviderSource.Branches);
                project.SetProperty("VersionBranchPrefix", "2.");
                project.SetDefaultDocumentName(retrievalMode == "Fresh" ? "Uncached" : "CLI");
                await projectRepository.UpdateAsync(project, autoSave: true);

                if (retrievalMode is "ExpiredFallback" or "ExpiredRefresh")
                {
                    var documentRepository = GetRequiredService<IDocumentRepository>();
                    var cachedDocument = await documentRepository.FindAsync(project.Id, documentName, "en", "2.0.0");
                    cachedDocument.LastCachedTime = DateTime.Now.AddDays(-1);
                    await documentRepository.UpdateAsync(cachedDocument, autoSave: true);
                    if (retrievalMode == "ExpiredFallback")
                    {
                        repositoryManager.GetFileRawStringContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                            .Returns(Task.FromException<string>(new HttpRequestException("Document source unavailable.")));
                    }
                }

                var document = defaultDocument
                    ? await documentAppService.GetDefaultAsync(new GetDefaultDocumentInput
                    {
                        ProjectId = project.Id,
                        LanguageCode = "en",
                        Version = "0.0"
                    })
                    : await documentAppService.GetAsync(new GetDocumentInput
                    {
                        ProjectId = project.Id,
                        Name = documentName,
                        LanguageCode = "en",
                        Version = "0.0"
                    });

                document.Name.ShouldBe(documentName);
                document.Version.ShouldBe("2.0.0");
                document.Content.ShouldBe(retrievalMode is "Fresh" or "Development" or "ExpiredRefresh" ? "stringContent" : "this is abp cli");
                document.Project.Id.ShouldBe(project.Id);
                document.Project.GetProperty<string>("GitHubAccessToken").ShouldBeNull();
                document.Project.GetProperty<string>("GitHubUserAgent").ShouldBeNull();
                document.Project.ExtraProperties.Keys.ShouldBe(new[] { "GithubVersionProviderSource", "VersionBranchPrefix" }, ignoreOrder: true);
                document.Project.GetProperty<GithubVersionProviderSource>("GithubVersionProviderSource")
                    .ShouldBe(GithubVersionProviderSource.Branches);
                document.Project.GetProperty<string>("VersionBranchPrefix").ShouldBe("2.");

                var json = JsonSerializer.Serialize(document, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                json.ShouldNotContain(token);
                json.ShouldNotContain(userAgent);
                json.ShouldNotContain(customSecret);
                project.GetProperty<string>("GitHubAccessToken").ShouldBe(token);
                project.GetProperty<string>("GitHubUserAgent").ShouldBe(userAgent);
                project.GetProperty<string>("CustomSecret").ShouldBe(customSecret);
                project.GetProperty<string>("GitHubRootUrl").ShouldNotBeNullOrEmpty();

                if (retrievalMode == "Cached")
                {
                    await repositoryManager.DidNotReceive().GetFileRawStringContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
                }
                else
                {
                    await repositoryManager.Received().GetFileRawStringContentAsync(Arg.Any<string>(), token, userAgent);
                }

                await uow.CompleteAsync();
            }

            var savedProject = await projectRepository.GetAsync(testData.ProjectId);
            savedProject.GetProperty<string>("GitHubAccessToken").ShouldBe(token);
            savedProject.GetProperty<string>("GitHubUserAgent").ShouldBe(userAgent);
            savedProject.GetProperty<string>("CustomSecret").ShouldBe(customSecret);
            savedProject.GetProperty<string>("GitHubRootUrl").ShouldNotBeNullOrEmpty();
        }

        [Fact]
        public async Task Should_Not_Return_A_Stored_Document_Outside_Of_The_Document_Root()
        {
            const string documentName = "../../../secret.md";
            var testData = GetRequiredService<DocsTestData>();
            var documentAppService = GetRequiredService<IDocumentAppService>();
            var repositoryManager = GetRequiredService<IGithubRepositoryManager>();

            await GetRequiredService<IDocumentRepository>().InsertAsync(new Document(Guid.NewGuid(), testData.ProjectId,
                documentName, "2.0.0", "en", documentName, "secret", "md", null, "https://github.com/abpframework/abp/tree/2.0.0/",
                "https://raw.githubusercontent.com/abpframework/abp/2.0.0/", "/", DateTime.Now, DateTime.Now, DateTime.Now), autoSave: true);

            await Should.ThrowAsync<DocumentNotFoundException>(() => documentAppService.GetAsync(new GetDocumentInput
            {
                ProjectId = testData.ProjectId,
                Name = documentName,
                LanguageCode = "en",
                Version = "2.0.0"
            }));

            await Should.ThrowAsync<ResourceNotFoundException>(() => documentAppService.GetResourceAsync(new GetDocumentResourceInput
            {
                ProjectId = testData.ProjectId,
                Name = "../../../secret.png",
                LanguageCode = "en",
                Version = "2.0.0"
            }));

            await repositoryManager.DidNotReceive().GetFileRawStringContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
            await repositoryManager.DidNotReceive().GetFileRawByteArrayContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task Search_Should_Not_Return_Indexed_Documents_Outside_Of_The_Document_Root()
        {
            var result = await GetRequiredService<IDocumentAppService>().SearchAsync(new DocumentSearchInput
            {
                ProjectId = GetRequiredService<DocsTestData>().ProjectId,
                Context = "test",
                LanguageCode = "en",
                Version = "2.0.0"
            });

            result.Items.ShouldHaveSingleItem().Name.ShouldBe("CLI.md");
        }
    }
}
