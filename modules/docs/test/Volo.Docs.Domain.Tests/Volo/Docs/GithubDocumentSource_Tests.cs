using System.Threading.Tasks;
using Shouldly;
using Volo.Docs.Documents;
using Volo.Docs.GitHub.Documents;
using Volo.Docs.Projects;
using Xunit;

namespace Volo.Docs
{
    public class GithubDocumentSource_Tests : DocsDomainTestBase
    {
        private readonly IDocumentSourceFactory _documentSourceFactory;
        private readonly IProjectRepository _projectRepository;
        private readonly DocsTestData _testData;

        public GithubDocumentSource_Tests()
        {
            _documentSourceFactory = GetRequiredService<IDocumentSourceFactory>();
            _projectRepository = GetRequiredService<IProjectRepository>();
            _testData = GetRequiredService<DocsTestData>();
        }

        [Fact]
        public async Task GetDocumentAsync()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);

            var project = await _projectRepository.FindAsync(_testData.ProjectId);
            project.ShouldNotBeNull();

            var document = await source.GetDocumentAsync(project, "index2", "en", "0.123.0");
            document.ShouldNotBeNull();

            document.Name.ShouldBe("index2");
            document.FileName.ShouldBe("index2");
            document.Version.ShouldBe("0.123.0");
            document.Content.ShouldBe("stringContent");
        }

        [Fact]
        public async Task GetVersionsAsync()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);

            var project = await _projectRepository.FindAsync(_testData.ProjectId);
            project.ShouldNotBeNull();

            var document = await source.GetVersionsAsync(project);
            document.ShouldNotBeNull();

            document.Count.ShouldBe(1);
            document.ShouldContain(x => x.Name == "0.15.0" && x.DisplayName == "0.15.0");
        }

        [Fact]
        public async Task GetResource()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);

            var project = await _projectRepository.FindAsync(_testData.ProjectId);
            project.ShouldNotBeNull();

            var documentResource = await source.GetResource(project, "index.md", "en", "0.123.0");
            documentResource.ShouldNotBeNull();

            documentResource.Content.ShouldBe(new byte[]
            {
                0x01, 0x02, 0x03
            });
        }

        [Fact]
        public async Task GetResource_Should_Allow_Shared_Resources_Under_The_Document_Root()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);
            var project = await _projectRepository.FindAsync(_testData.ProjectId);

            var documentResource = await source.GetResource(project, "../images/logo.png", "en", "0.123.0");

            documentResource.ShouldNotBeNull();
        }

        [Theory]
        [InlineData("../../src/appsettings.json", "en", "0.123.0")]
        [InlineData("..\\..\\src\\appsettings.json", "en", "0.123.0")]
        [InlineData("%2e%2e/%2e%2e/src/appsettings.json", "en", "0.123.0")]
        [InlineData("index.md", "../..", "0.123.0")]
        [InlineData("index.md", "en", "..")]
        [InlineData("index.md", "en", "main/../../other")]
        public async Task GetResource_Should_Not_Leave_The_Document_Root(string resourceName, string languageCode, string version)
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);
            var project = await _projectRepository.FindAsync(_testData.ProjectId);

            await Should.ThrowAsync<ResourceNotFoundException>(() => source.GetResource(project, resourceName, languageCode, version));
        }

        [Fact]
        public async Task GetDocumentAsync_Should_Not_Leave_The_Document_Root()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);
            var project = await _projectRepository.FindAsync(_testData.ProjectId);

            await Should.ThrowAsync<DocumentNotFoundException>(() => source.GetDocumentAsync(project, "../../src/appsettings.json", "en", "0.123.0"));
        }

        [Fact]
        public async Task GetLanguageListAsync_Should_Reject_A_Version_That_Moves_The_Document_Root()
        {
            var source = _documentSourceFactory.Create(GithubDocumentSource.Type);
            var project = await _projectRepository.FindAsync(_testData.ProjectId);

            await Should.ThrowAsync<DocumentNotFoundException>(() => source.GetLanguageListAsync(project, ".."));
        }
    }
}
