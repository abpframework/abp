#nullable enable

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Volo.Abp.Modularity;
using Xunit;

namespace Volo.Abp.OpenIddict.Integration;

[DependsOn(typeof(AuthorizationEndpointGrantTypeTestModule))]
public class AuthorizationInteractionCookieConsentTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<CookiePolicyOptions>(options => options.CheckConsentNeeded = _ => true);
    }

    // The test pipeline is built in the initialization, the cookie policy must be the first middleware.
    public override void OnPreApplicationInitialization(ApplicationInitializationContext context)
    {
        context.GetApplicationBuilder().UseCookiePolicy();
    }
}

public class AuthorizationInteraction_CookieConsent_Integration_Tests : AbpAspNetCoreIntegratedTestBase<AuthorizationInteractionCookieConsentTestModule>
{
    private const string LoginPath = "/Account/Login";
    private const string SelectAccountPath = "/Account/SelectAccount";

    private readonly CookieContainer _cookies = new();

    [Theory]
    [InlineData("prompt=select_account", SelectAccountPath, false)]
    [InlineData("prompt=select_account", SelectAccountPath, true)]
    [InlineData("prompt=login", LoginPath, false)]
    [InlineData("prompt=login", LoginPath, true)]
    [InlineData("max_age=0", LoginPath, false)]
    [InlineData("max_age=0", LoginPath, true)]
    public async Task Should_Ask_Only_Once_For_An_Authorization_Request(string parameter, string interactionPath, bool hasConsent)
    {
        if (hasConsent)
        {
            AddCookie(".AspNet.Consent", "yes");
        }

        await LoginAsync();

        (await AuthorizeAsync(parameter)).ShouldBe(interactionPath);
        (await AuthorizeAsync(parameter)).ShouldBe("code");

        // The next request must ask again.
        (await AuthorizeAsync(parameter)).ShouldBe(interactionPath);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_Ask_To_Login_Only_Once_If_Select_Account_Is_Also_Required(bool hasConsent)
    {
        if (hasConsent)
        {
            AddCookie(".AspNet.Consent", "yes");
        }

        const string parameter = "prompt=login%20select_account";

        (await AuthorizeAsync(parameter)).ShouldBe(LoginPath);
        await LoginAsync();
        (await AuthorizeAsync(parameter)).ShouldBe(SelectAccountPath);
        (await AuthorizeAsync(parameter)).ShouldBe("code");
    }

    [Theory]
    [InlineData("prompt=select_account", SelectAccountPath)]
    [InlineData("prompt=login", LoginPath)]
    public async Task Should_Not_Accept_A_Cookie_That_Is_Not_Created_By_The_Server(string parameter, string interactionPath)
    {
        await LoginAsync();

        (await AuthorizeAsync(parameter)).ShouldBe(interactionPath);
        _cookies.GetCookies(Client.BaseAddress!).Single(cookie => cookie.Name.StartsWith(".Abp.OpenIddict.Interaction")).Value = "true";

        (await AuthorizeAsync(parameter)).ShouldBe(interactionPath);
    }

    [Theory]
    [InlineData("prompt=select_account", "state", SelectAccountPath, false)]
    [InlineData("prompt=select_account", "state", SelectAccountPath, true)]
    [InlineData("prompt=login", "state", LoginPath, false)]
    [InlineData("prompt=login", "state", LoginPath, true)]
    [InlineData("max_age=0", "state", LoginPath, false)]
    [InlineData("max_age=0", "state", LoginPath, true)]
    [InlineData("prompt=login", "nonce", LoginPath, false)]
    [InlineData("prompt=login", "code_challenge_method=S256&code_challenge", LoginPath, false)]
    public async Task Should_Ask_For_Each_Authorization_Request(string parameter, string requestParameter, string interactionPath, bool hasConsent)
    {
        if (hasConsent)
        {
            AddCookie(".AspNet.Consent", "yes");
        }

        await LoginAsync();

        var firstRequest = $"{parameter}&{requestParameter}={new string('1', 43)}";
        var secondRequest = $"{parameter}&{requestParameter}={new string('2', 43)}";

        // The first request is not completed when the second one starts.
        (await AuthorizeAsync(firstRequest)).ShouldBe(interactionPath);
        (await AuthorizeAsync(secondRequest)).ShouldBe(interactionPath);

        (await AuthorizeAsync(firstRequest)).ShouldBe("code");
        (await AuthorizeAsync(secondRequest)).ShouldBe("code");
    }

    [Theory]
    [InlineData("prompt=select_account", SelectAccountPath)]
    [InlineData("prompt=login", LoginPath)]
    public async Task Should_Not_Ask_Again_If_The_Language_Is_Changed_On_The_Page(string parameter, string interactionPath)
    {
        await LoginAsync();

        // Switching the language replaces the culture in the return URL.
        (await AuthorizeAsync(parameter + "&state=1&culture=en&ui-culture=en")).ShouldBe(interactionPath);
        (await AuthorizeAsync(parameter + "&state=1&culture=tr&ui-culture=tr")).ShouldBe("code");
    }

    [Theory]
    [InlineData("prompt=login", false)]
    [InlineData("prompt=login", true)]
    [InlineData("max_age=0", false)]
    [InlineData("max_age=0", true)]
    public async Task Should_Ask_To_Login_Again_After_A_Normal_Login(string parameter, bool hasConsent)
    {
        if (hasConsent)
        {
            AddCookie(".AspNet.Consent", "yes");
        }

        (await AuthorizeAsync("state=1")).ShouldBe(LoginPath);
        await LoginAsync();
        (await AuthorizeAsync("state=1")).ShouldBe("code");

        (await AuthorizeAsync(parameter)).ShouldBe(LoginPath);
    }

    [Fact]
    public async Task Should_Limit_The_Cookies_Of_The_Abandoned_Requests()
    {
        await LoginAsync();

        for (var i = 0; i < 25; i++)
        {
            (await AuthorizeAsync("prompt=login&state=" + i)).ShouldBe(LoginPath);
        }

        _cookies.GetCookies(Client.BaseAddress!).Count(cookie => cookie.Name.StartsWith(".Abp.OpenIddict.Interaction")).ShouldBeLessThanOrEqualTo(10);

        (await AuthorizeAsync("prompt=login&state=24")).ShouldBe("code");
    }

    private async Task LoginAsync()
    {
        using var response = await SendAsync(HttpMethod.Post, "/test/grant-type/login");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // Returns "code" if the client gets the authorization code, otherwise the path of the page the user is redirected to.
    private async Task<string> AuthorizeAsync(string parameter)
    {
        using var response = await SendAsync(HttpMethod.Get,
            "/connect/authorize?client_id=" + AuthorizationEndpointGrantTypeTestModule.CodeClientId +
            "&response_type=code&redirect_uri=" + Uri.EscapeDataString(AuthorizationEndpointGrantTypeTestModule.RedirectUri) +
            "&" + parameter);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = new Uri(Client.BaseAddress!, response.Headers.Location!);
        return location.AbsoluteUri.StartsWith(AuthorizationEndpointGrantTypeTestModule.RedirectUri + "?code=")
            ? "code"
            : location.AbsolutePath;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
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

    private void AddCookie(string name, string value)
    {
        _cookies.Add(Client.BaseAddress!, new Cookie(name, value));
    }
}
