using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Shouldly;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.UI.RazorPages;

public class AbpPageModel_RedirectUrl_Tests : AbpAspNetCoreMvcUiTestBase
{
    [Theory]
    [InlineData("/home", null, "/home")]
    [InlineData("/home", "#/users", "/home#/users")]
    [InlineData("/", "/example.com", "/")]
    [InlineData("/", "\\example.com", "/")]
    [InlineData("/", "//example.com", "/")]
    public async Task Should_Only_Append_A_Fragment_To_The_Return_Url(string returnUrl, string returnUrlHash, string expected)
    {
        var page = new RedirectTestPageModel
        {
            LazyServiceProvider = GetRequiredService<IAbpLazyServiceProvider>(),
            Url = new UrlHelper(new ActionContext(new DefaultHttpContext { RequestServices = ServiceProvider }, new RouteData(), new ActionDescriptor()))
        };

        (await page.GetRedirectUrlForTestAsync(returnUrl, returnUrlHash)).ShouldBe(expected);
    }

    private class RedirectTestPageModel : AbpPageModel
    {
        public Task<string> GetRedirectUrlForTestAsync(string returnUrl, string returnUrlHash)
        {
            return GetRedirectUrlAsync(returnUrl, returnUrlHash);
        }
    }
}
