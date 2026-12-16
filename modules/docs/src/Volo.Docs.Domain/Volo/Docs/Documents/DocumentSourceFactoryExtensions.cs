using Volo.Docs.GitHub.Documents;
using Volo.Docs.Projects;

namespace Volo.Docs.Documents
{
    public static class DocumentSourceFactoryExtensions
    {
        public static bool IsUnderDocumentRoot(this IDocumentSourceFactory documentSourceFactory, Project project, string version, string languageCode, string path)
        {
            return documentSourceFactory.Create(project.DocumentStoreType) is not GithubDocumentSource githubDocumentSource ||
                   githubDocumentSource.IsUnderDocumentRoot(project, version, languageCode, path);
        }
    }
}
