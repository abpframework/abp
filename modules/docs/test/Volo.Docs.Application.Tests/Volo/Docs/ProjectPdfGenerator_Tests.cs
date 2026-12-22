using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Docs.Documents;
using Volo.Docs.Projects;
using Volo.Docs.Projects.Pdf;
using Xunit;

namespace Volo.Docs
{
    public class ProjectPdfGenerator_Tests : DocsApplicationTestBase
    {
        private readonly List<PdfDocument> _renderedDocuments = new();

        protected override void AfterAddApplication(IServiceCollection services)
        {
            base.AfterAddApplication(services);

            var renderer = Substitute.For<IHtmlToPdfRenderer>();
            renderer.RenderAsync(default, default, default).ReturnsForAnyArgs(callInfo =>
            {
                _renderedDocuments.AddRange(callInfo.ArgAt<List<PdfDocument>>(2));
                return Task.FromResult<Stream>(new MemoryStream());
            });
            services.AddSingleton(renderer);
            services.AddSingleton(Substitute.For<IProjectPdfFileStore>());
        }

        [Fact]
        public async Task Should_Not_Use_A_Stored_Document_Outside_Of_The_Document_Root()
        {
            const string documentName = "../../../secret.md";
            var testData = GetRequiredService<DocsTestData>();
            var documentRepository = GetRequiredService<IDocumentRepository>();
            var project = await GetRequiredService<IProjectRepository>().GetAsync(testData.ProjectId);

            await InsertDocumentAsync(documentRepository, testData.ProjectId, "docs-nav.json", "json",
                "{\"items\":[{\"text\":\"CLI\",\"path\":\"CLI.md\"},{\"text\":\"Secret\",\"path\":\"" + documentName + "\"}]}");
            await InsertDocumentAsync(documentRepository, testData.ProjectId, documentName, "md", "secret");

            await GetRequiredService<IProjectPdfGenerator>().GenerateAsync(project, "2.0.0", "en");

            _renderedDocuments.ShouldContain(x => x.Document.Name == "CLI.md");
            _renderedDocuments.ShouldNotContain(x => x.Document.Name == documentName);
        }

        private static Task InsertDocumentAsync(IDocumentRepository repository, Guid projectId, string name, string format, string content)
        {
            return repository.InsertAsync(new Document(Guid.NewGuid(), projectId, name, "2.0.0", "en", name, content, format, null,
                "https://github.com/abpframework/abp/tree/2.0.0/docs/", "https://raw.githubusercontent.com/abpframework/abp/2.0.0/docs/en/",
                "/", DateTime.Now, DateTime.Now, DateTime.Now), autoSave: true);
        }
    }
}
