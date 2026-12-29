using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Server;
using Shouldly;
using Xunit;

namespace Volo.Abp.OpenIddict;

public class AbpOpenIddictRequestHelper_Tests
{
    [Theory]
    [InlineData("", "/connect/authorize")]
    [InlineData("", "/connect/authorize/")]
    [InlineData("", "/Connect/Authorize")]
    [InlineData("", "~/connect/authorize")]
    [InlineData("", "/connect/authorize/callback")]
    [InlineData("", "/custom/authorize")]
    [InlineData("", "https://auth.abp.io/connect/authorize")]
    [InlineData("/app", "/app/connect/authorize")]
    [InlineData("/app", "~/connect/authorize")]
    [InlineData("/app", "https://auth.abp.io/app/connect/authorize")]
    [InlineData("/connect", "/connect/connect/authorize")]
    [InlineData("/café", "/caf%C3%A9/connect/authorize")]
    public async Task Should_Get_The_Request_From_An_Authorization_Endpoint(string pathBase, string path)
    {
        var request = await new AbpOpenIddictRequestHelper().GetFromAuthorizationReturnUrlAsync(
            path + "?client_id=1&login_hint=john%40abp.io#tab", CreateHttpContext(pathBase));

        request.ShouldNotBeNull();
        request.ClientId.ShouldBe("1");
        request.LoginHint.ShouldBe("john@abp.io");
    }

    [Theory]
    [InlineData("", "/")]
    [InlineData("", "/orders")]
    [InlineData("", "/connect/authorize-orders")]
    [InlineData("", "/orders/connect/authorize")]
    [InlineData("", "/connect/token")]
    [InlineData("", "https://auth.abp.io/orders")]
    [InlineData("", "https://")]
    [InlineData("/app", "/app/orders")]
    [InlineData("/app", "/connect/authorize")]
    public async Task Should_Not_Get_The_Request_From_Another_Page(string pathBase, string path)
    {
        (await new AbpOpenIddictRequestHelper().GetFromAuthorizationReturnUrlAsync(
            path + "?client_id=1&returnUrl=/connect/authorize", CreateHttpContext(pathBase))).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#tab")]
    [InlineData("/connect/authorize")]
    public async Task Should_Not_Get_The_Request_If_There_Is_No_Query_String(string returnUrl)
    {
        (await new AbpOpenIddictRequestHelper().GetFromAuthorizationReturnUrlAsync(
            returnUrl, CreateHttpContext(""))).ShouldBeNull();
    }

    private static HttpContext CreateHttpContext(string pathBase)
    {
        var services = new ServiceCollection();
        services.Configure<OpenIddictServerOptions>(options =>
        {
            options.AuthorizationEndpointUris.Add(new Uri("connect/authorize", UriKind.Relative));
            options.AuthorizationEndpointUris.Add(new Uri("connect/authorize/callback", UriKind.Relative));
            options.AuthorizationEndpointUris.Add(new Uri("https://auth.abp.io/custom/authorize"));
        });

        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        httpContext.Request.PathBase = pathBase;
        return httpContext;
    }
}
