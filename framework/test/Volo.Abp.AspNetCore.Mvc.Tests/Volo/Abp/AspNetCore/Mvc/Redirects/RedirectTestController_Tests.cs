using System.Net;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Redirects;

public class RedirectTestController_Tests : AspNetCoreMvcTestBase
{
    [Theory]
    [InlineData("/home", null, "/home")]
    [InlineData("/home", "#/users", "/home#/users")]
    [InlineData("/", "/example.com", "/")]
    [InlineData("/", "\\example.com", "/")]
    [InlineData("/", "//example.com", "/")]
    public async Task Should_Only_Append_A_Fragment_To_The_Return_Url(string returnUrl, string returnUrlHash, string expected)
    {
        var url = "/api/redirect-test?returnUrl=" + WebUtility.UrlEncode(returnUrl);
        if (returnUrlHash != null)
        {
            url += "&returnUrlHash=" + WebUtility.UrlEncode(returnUrlHash);
        }

        var response = await GetResponseAsync(url, HttpStatusCode.Redirect);

        response.Headers.Location!.OriginalString.ShouldBe(expected);
    }
}
