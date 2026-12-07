using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Security.Claims;
using Volo.Abp.UI.Navigation.Urls;
using Xunit;

namespace Volo.Abp.Account.Web.Pages.Account;

public class Manage_ReturnUrl_Tests : AbpAccountWebTestBase
{
    [Theory]
    [InlineData("/home", "/home")]
    [InlineData("https://auth.example.com", "https://auth.example.com")]
    [InlineData("https://auth.example.com/home", "https://auth.example.com/home")]
    [InlineData("https://auth.example.com?theme=dark", "https://auth.example.com?theme=dark")]
    [InlineData("https://auth.example.com#profile", "https://auth.example.com#profile")]
    [InlineData("https://auth.example.com:443/home", "https://auth.example.com:443/home")]
    [InlineData("https://auth.example.com/home?file=a\\b", "https://auth.example.com/home?file=a\\b")]
    [InlineData("https://auth.example.com/a\\b", null)]
    [InlineData("https://www.abp.io/sign-in", "https://www.abp.io/sign-in")]
    [InlineData("https://auth.example.com@other.com/", null)]
    [InlineData("https://auth.example.com.other.com/", null)]
    [InlineData("https://other.com/", null)]
    public async Task Should_Only_Keep_Allowed_Return_Urls(string returnUrl, string expected)
    {
        (await CreatePageAsync(returnUrl, post: false)).ReturnUrl.ShouldBe(expected);
        (await CreatePageAsync(returnUrl, post: true)).ReturnUrl.ShouldBe(expected);
    }

    [Theory]
    [InlineData("https://auth.example.com/portal", "https://auth.example.com/portal")]
    [InlineData("https://auth.example.com/portal?theme=dark", "https://auth.example.com/portal?theme=dark")]
    [InlineData("https://auth.example.com/portal/home", "https://auth.example.com/portal/home")]
    [InlineData("https://auth.example.com/portal2", null)]
    [InlineData("https://auth.example.com/", null)]
    public async Task Should_Only_Keep_Urls_Under_The_Path_Base(string returnUrl, string expected)
    {
        (await CreatePageAsync(returnUrl, post: false, pathBase: "/portal")).ReturnUrl.ShouldBe(expected);
    }

    private async Task<ManageModel> CreatePageAsync(string returnUrl, bool post, string pathBase = null)
    {
        GetRequiredService<IOptions<AppUrlOptions>>().Value.RedirectAllowedUrls.AddIfNotContains("https://www.abp.io");

        using var scope = ServiceProvider.CreateScope();
        var page = CreatePage<ManageModel>(scope.ServiceProvider);
        page.HttpContext.Request.Scheme = "https";
        page.HttpContext.Request.Host = new HostString("auth.example.com");
        page.HttpContext.Request.PathBase = pathBase;
        page.ReturnUrl = returnUrl;

        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(AbpClaimTypes.UserId, GetRequiredService<AccountTestData>().UserJohnId.ToString())
        }, "Test"));
        using (scope.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>().Change(user))
        {
            if (post)
            {
                await page.OnPostAsync();
            }
            else
            {
                await page.OnGetAsync();
            }
        }

        return page;
    }
}
