using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Volo.Docs.Documents;
using Volo.Docs.GitHub.Documents;
using Xunit;

namespace Volo.Docs
{
    public class DocumentUrlsCache_Tests : DocsApplicationTestBase
    {
        private readonly IDistributedCache _cache = Substitute.For<IDistributedCache>();

        protected override void AfterAddApplication(IServiceCollection services)
        {
            base.AfterAddApplication(services);
            _cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((byte[])null);
            services.Replace(ServiceDescriptor.Singleton(_cache));
            services.AddSingleton(Substitute.For<IHostEnvironment>());
        }

        [Theory]
        [InlineData(false, 60)]
        [InlineData(true, 5)]
        public async Task Should_Cache_Urls(bool isSourceUnavailable, int expectedMinutes)
        {
            GetRequiredService<IGithubRepositoryManager>()
                .GetFileRawStringContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
                .Returns(_ => isSourceUnavailable
                    ? Task.FromException<string>(new HttpRequestException("Unavailable"))
                    : Task.FromResult("{\"items\":[{\"text\":\"CLI\",\"path\":\"CLI.md\"}]}"));

            await GetRequiredService<IDocumentAppService>().GetUrlsAsync("/docs/");

            await _cache.Received(1).SetAsync(
                Arg.Is<string>(x => x.Contains("DocumentUrls")),
                Arg.Any<byte[]>(),
                Arg.Is<DistributedCacheEntryOptions>(x => x.AbsoluteExpirationRelativeToNow == TimeSpan.FromMinutes(expectedMinutes)),
                Arg.Any<CancellationToken>());
        }
    }
}
