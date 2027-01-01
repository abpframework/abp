#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.Applications;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.OpenIddict.Integration;

[DependsOn(typeof(AuthorizationEndpointGrantTypeTestModule))]
public class ConsentPageTestModule : AbpModule
{
    public const string ClientId = "consent-client";
    public const string ClientName = "Consent Test Client";

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // The test project is not a web project, so MVC does not find the compiled views of the package.
        context.Services.GetSingletonInstance<ApplicationPartManager>().ApplicationParts
            .Add(new CompiledRazorAssemblyPart(typeof(AbpOpenIddictAspNetCoreModule).Assembly));
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        using var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin();

        var client = new AbpApplicationDescriptor
        {
            ClientId = ClientId,
            DisplayName = ClientName,
            ClientType = OpenIddictConstants.ClientTypes.Public,
            ConsentType = OpenIddictConstants.ConsentTypes.Explicit,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                OpenIddictConstants.Permissions.ResponseTypes.Code
            }
        };
        client.RedirectUris.Add(new Uri(AuthorizationEndpointGrantTypeTestModule.RedirectUri));
        await scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>().CreateAsync(client);

        await uow.CompleteAsync();
    }
}

public class ConsentPage_Integration_Tests : AbpAspNetCoreIntegratedTestBase<ConsentPageTestModule>
{
    private readonly CookieContainer _cookies = new();

    [Fact]
    public void Should_Not_Depend_On_The_Mvc_UI_Packages()
    {
        typeof(AbpOpenIddictAspNetCoreModule).Assembly.GetReferencedAssemblies()
            .ShouldNotContain(assembly => assembly.Name!.StartsWith("Volo.Abp.AspNetCore.Mvc.UI"));
    }

    [Fact]
    public async Task Should_Show_The_Consent_Page_Without_A_Theme()
    {
        var html = await GetConsentPageAsync();

        html.ShouldContain("<!DOCTYPE html>");
        html.ShouldContain(ConsentPageTestModule.ClientName);
        html.ShouldContain("action=\"/connect/authorize/callback\"");
    }

    [Theory]
    [InlineData("accept", "?code=")]
    [InlineData("deny", "?error=access_denied")]
    public async Task Should_Return_To_The_Client(string button, string expected)
    {
        var fields = Regex.Matches(await GetConsentPageAsync(), "<input name=\"([^\"]+)\" type=\"hidden\" value=\"([^\"]*)\"|<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\"")
            .Select(match => match.Groups[1].Success ? (match.Groups[1].Value, match.Groups[2].Value) : (match.Groups[3].Value, match.Groups[4].Value))
            .Select(field => new KeyValuePair<string, string>(field.Item1, WebUtility.HtmlDecode(field.Item2)))
            .Append(new KeyValuePair<string, string>(button, button));

        using var response = await SendAsync(HttpMethod.Post, "/connect/authorize/callback", new FormUrlEncodedContent(fields));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldStartWith(AuthorizationEndpointGrantTypeTestModule.RedirectUri + expected);
    }

    private async Task<string> GetConsentPageAsync()
    {
        using var login = await SendAsync(HttpMethod.Post, "/test/grant-type/login");
        login.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var response = await SendAsync(HttpMethod.Get,
            "/connect/authorize?client_id=" + ConsentPageTestModule.ClientId +
            "&response_type=code&redirect_uri=" + Uri.EscapeDataString(AuthorizationEndpointGrantTypeTestModule.RedirectUri));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        var cookies = _cookies.GetCookieHeader(Client.BaseAddress!);
        if (cookies.Length > 0)
        {
            request.Headers.Add("Cookie", cookies);
        }

        var response = await Client.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            setCookies.ToList().ForEach(cookie => _cookies.SetCookies(Client.BaseAddress!, cookie));
        }

        return response;
    }
}
