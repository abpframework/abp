using System;
using System.Net;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Caching;
using Volo.CmsKit.Pages;
using Xunit;

namespace Volo.CmsKit.PublicWebTests;

public class PublicLookupCache_Http_Tests : CmsKitPublicWebTestBase
{
    [Theory]
    [InlineData(12)]
    [InlineData(257)]
    public async Task Unknown_Dynamic_Page_Routes_Should_Allow_The_Normal_Route_To_Continue(int length)
    {
        var recorder = GetRequiredService<LookupRecordingCache>();
        recorder.Writes.Clear();
        using var response = await Client.GetAsync("/cms-fallback/" + new string('a', length));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Fallback");
        recorder.Writes.ShouldNotContain(key => key.Contains("CmsPage_"));
    }

    [Fact]
    public async Task Page_Cached_Under_Another_Spelling_Should_Not_Claim_The_Route()
    {
        // Written by an earlier version, which cached pages under the requested spelling.
        await GetRequiredService<IDistributedCache<PageCacheItem>>()
            .SetAsync(PageCacheItem.GetKey("cms-fallback/stale-alias"), new PageCacheItem { Id = Guid.NewGuid(), Slug = "cms-fallback/Stale-Alias", Title = "Stale" });

        using var response = await Client.GetAsync("/cms-fallback/stale-alias");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Fallback");
    }
}
