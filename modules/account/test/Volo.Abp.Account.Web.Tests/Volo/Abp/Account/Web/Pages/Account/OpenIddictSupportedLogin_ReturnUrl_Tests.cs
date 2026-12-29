using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Volo.Abp.Account.Web.Pages.Account;

public class OpenIddictSupportedLogin_ReturnUrl_Tests : AbpAccountWebTestBase<AbpAccountWebOpenIddictTestModule>
{
    private const string TenantId = "6b8d2f0e-3c0b-4c55-9b0a-0f6f5f0d3c11";

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData(TenantId)]
    public async Task Should_Not_Use_The_Parameters_Of_Another_Page(string tenant)
    {
        using var scope = ServiceProvider.CreateScope();
        var page = CreateLoginPage(scope.ServiceProvider, "/orders", tenant);

        (await page.OnGetAsync()).ShouldBeOfType<PageResult>();

        page.LoginInput.UserNameOrEmailAddress.ShouldBeNull();
        page.Response.Headers.SetCookie.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Use_The_Parameters_Of_The_Authorization_Request()
    {
        using var scope = ServiceProvider.CreateScope();
        var page = CreateLoginPage(scope.ServiceProvider, "/connect/authorize", TenantId);

        (await page.OnGetAsync()).ShouldBeOfType<PageResult>();

        page.LoginInput.UserNameOrEmailAddress.ShouldBe("john");
        page.Response.Headers.SetCookie.ToString().ShouldContain(TenantResolverConsts.DefaultTenantKey + "=" + TenantId);
    }

    [Fact]
    public async Task Should_Ignore_The_Tenant_Of_The_Authorization_Request_If_It_Is_Not_An_Id()
    {
        using var scope = ServiceProvider.CreateScope();
        var page = CreateLoginPage(scope.ServiceProvider, "/connect/authorize", "not-a-guid");

        (await page.OnGetAsync()).ShouldBeOfType<PageResult>();

        page.LoginInput.UserNameOrEmailAddress.ShouldBe("john");
        page.Response.Headers.SetCookie.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/orders", false)]
    [InlineData("/connect/authorize", true)]
    public async Task Should_Only_Cancel_An_Authorization_Request(string path, bool isAuthorizationRequest)
    {
        using var scope = ServiceProvider.CreateScope();
        var page = CreateLoginPage(scope.ServiceProvider, path, TenantId);
        var transaction = new OpenIddictServerTransaction();
        page.HttpContext.Features.Set(new OpenIddictServerAspNetCoreFeature { Transaction = transaction });

        var result = await page.OnPostAsync("Cancel");

        if (isAuthorizationRequest)
        {
            result.ShouldBeOfType<ForbidResult>();
            transaction.Request!.ClientId.ShouldBe("1");
        }
        else
        {
            result.ShouldBeOfType<RedirectResult>().Url.ShouldBe("~/");
            transaction.Request.ShouldBeNull();
        }
    }

    private LoginModel CreateLoginPage(IServiceProvider serviceProvider, string path, string tenant)
    {
        var page = CreatePage<LoginModel>(serviceProvider);
        page.ShouldBeOfType<OpenIddictSupportedLoginModel>();
        page.ReturnUrl = $"{path}?client_id=1&login_hint=john&{TenantResolverConsts.DefaultTenantKey}={tenant}";
        return page;
    }
}
