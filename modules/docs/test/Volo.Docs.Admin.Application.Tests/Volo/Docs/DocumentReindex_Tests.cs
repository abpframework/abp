using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Docs.Admin.Documents;
using Volo.Docs.Admin.Projects;
using Volo.Docs.Documents;
using Volo.Docs.Documents.FullSearch.Elastic;
using Xunit;

namespace Volo.Docs
{
    public class DocumentReindex_Tests : DocsAdminApplicationTestBase
    {
        private const string OutOfRootDocumentName = "../../../secret.md";

        private IDocumentFullSearch _documentFullSearch;

        protected override void AfterAddApplication(IServiceCollection services)
        {
            base.AfterAddApplication(services);

            _documentFullSearch = Substitute.For<IDocumentFullSearch>();
            services.AddSingleton(_documentFullSearch);
        }

        [Fact]
        public async Task Should_Not_Index_A_Stored_Document_Outside_Of_The_Document_Root_Again()
        {
            var testData = GetRequiredService<DocsTestData>();
            var outOfRootDocument = await InsertOutOfRootDocumentAsync(testData.ProjectId);
            var cliDocument = await GetRequiredService<IDocumentRepository>().FindAsync(testData.ProjectId, "CLI.md", "en", "2.0.0");

            await GetRequiredService<IDocumentAdminAppService>().ReindexAsync(outOfRootDocument.Id);
            await GetRequiredService<IDocumentAdminAppService>().ReindexAsync(cliDocument.Id);

            await _documentFullSearch.Received().DeleteAsync(outOfRootDocument.Id, Arg.Any<CancellationToken>());
            await _documentFullSearch.DidNotReceive().AddOrUpdateAsync(Arg.Is<Document>(x => x.Name == OutOfRootDocumentName), Arg.Any<CancellationToken>());
            await _documentFullSearch.Received().AddOrUpdateAsync(Arg.Is<Document>(x => x.Name == "CLI.md"), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_Not_Index_Stored_Documents_Outside_Of_The_Document_Root_When_Reindexing_A_Project()
        {
            var testData = GetRequiredService<DocsTestData>();
            await InsertOutOfRootDocumentAsync(testData.ProjectId);
            var indexedDocuments = new List<Document>();
            await _documentFullSearch.AddOrUpdateManyAsync(Arg.Do<IEnumerable<Document>>(x => indexedDocuments.AddRange(x)), Arg.Any<CancellationToken>());

            await GetRequiredService<IProjectAdminAppService>().ReindexAsync(new ReindexInput { ProjectId = testData.ProjectId });

            indexedDocuments.ShouldContain(x => x.Name == "CLI.md");
            indexedDocuments.ShouldNotContain(x => x.Name == OutOfRootDocumentName);
        }

        private async Task<Document> InsertOutOfRootDocumentAsync(Guid projectId)
        {
            return await GetRequiredService<IDocumentRepository>().InsertAsync(new Document(Guid.NewGuid(), projectId,
                OutOfRootDocumentName, "2.0.0", "en", "secret.md", "secret", "md", null, "https://github.com/abpframework/abp/tree/2.0.0/",
                "https://raw.githubusercontent.com/abpframework/abp/2.0.0/", "/", DateTime.Now, DateTime.Now, DateTime.Now), autoSave: true);
        }
    }
}
