using System;
using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;
using Volo.Abp.AspNetCore.Authentication.JwtBearer;
using Volo.Abp.AspNetCore.Authentication.JwtBearer.DynamicClaims;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Client;

public class SharedHttpClientCookies_Tests : AbpIntegratedTest<SharedHttpClientCookies_Tests.TestModule>, IAsyncLifetime
{
    private static readonly WebProxy DefaultProxy = new("http://localhost:1") { BypassProxyOnLocal = true };

    private readonly ConcurrentQueue<(string Token, string Cookie)> _requests = new();
    private WebApplication _server;
    private string _serverUrl;

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IAuthenticationService, TokenAuthenticationService>());
        services.Configure<AbpClaimsPrincipalFactoryOptions>(options => options.RemoteRefreshUrl = _serverUrl + "/refresh");
        services.ConfigureHttpClientDefaults(builder =>
            builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { Proxy = DefaultProxy }));
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        // Rejects every token and sets a cookie, like an auth server that redirects to its login page.
        _server = builder.Build();
        _server.Run(context =>
        {
            _requests.Enqueue((context.Request.Headers.Authorization.ToString(), context.Request.Headers.Cookie.ToString()));
            context.Response.Cookies.Append("XSRF-TOKEN", "value");
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        });

        await _server.StartAsync();
        _serverUrl = _server.Urls.Single();
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task RemoteDynamicClaims_Should_Not_Send_The_Cookies_Of_Another_User()
    {
        await ShouldNotShareCookiesAsync(token =>
            GetRequiredService<RemoteDynamicClaimsPrincipalContributorCache>().GetAsync(Guid.NewGuid(), null, token));
    }

    [Fact]
    public async Task WebRemoteDynamicClaims_Should_Not_Send_The_Cookies_Of_Another_User()
    {
        await ShouldNotShareCookiesAsync(token =>
        {
            GetRequiredService<IHttpContextAccessor>().HttpContext = CreateHttpContext(token);
            return GetRequiredService<WebRemoteDynamicClaimsPrincipalContributorCache>().GetAsync(Guid.NewGuid());
        });
    }

    [Theory]
    [InlineData(RemoteDynamicClaimsPrincipalContributorCache.HttpClientName)]
    [InlineData(WebRemoteDynamicClaimsPrincipalContributorCache.HttpClientName)]
    public void Should_Keep_The_Default_Handler_Of_The_Application(string httpClientName)
    {
        HttpMessageHandler handler = GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(httpClientName);
        while (handler is DelegatingHandler delegatingHandler)
        {
            handler = delegatingHandler.InnerHandler;
        }

        var primaryHandler = handler.ShouldBeOfType<SocketsHttpHandler>();
        primaryHandler.Proxy.ShouldBeSameAs(DefaultProxy);
        primaryHandler.UseCookies.ShouldBeFalse();
    }

    private async Task ShouldNotShareCookiesAsync(Func<string, Task> sendAsync)
    {
        var tokens = new[] { CreateToken("alice"), CreateToken("bob") };
        foreach (var token in tokens)
        {
            await Should.ThrowAsync<HttpRequestException>(() => sendAsync(token));
        }

        _requests.Select(x => x.Token).ShouldBe(tokens.Select(x => "Bearer " + x));
        _requests.ShouldAllBe(x => x.Cookie == string.Empty);
    }

    private static string CreateToken(string userName)
    {
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", userName)]));
    }

    private HttpContext CreateHttpContext(string token)
    {
        return new DefaultHttpContext { RequestServices = ServiceProvider, Items = { ["token"] = token } };
    }

    [DependsOn(
        typeof(AbpAspNetCoreMvcClientTestModule),
        typeof(AbpAspNetCoreAuthenticationJwtBearerModule)
    )]
    public class TestModule : AbpModule
    {
        public override void PreConfigureServices(ServiceConfigurationContext context)
        {
            PreConfigure<WebRemoteDynamicClaimsPrincipalContributorOptions>(options => options.IsEnabled = true);
        }
    }

    private class TokenAuthenticationService : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string scheme)
        {
            var properties = new AuthenticationProperties();
            properties.StoreTokens([new AuthenticationToken { Name = "access_token", Value = (string)context.Items["token"] }]);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(), properties, "Bearer")));
        }

        public Task ChallengeAsync(HttpContext context, string scheme, AuthenticationProperties properties) => throw new NotSupportedException();

        public Task ForbidAsync(HttpContext context, string scheme, AuthenticationProperties properties) => throw new NotSupportedException();

        public Task SignInAsync(HttpContext context, string scheme, ClaimsPrincipal principal, AuthenticationProperties properties) => throw new NotSupportedException();

        public Task SignOutAsync(HttpContext context, string scheme, AuthenticationProperties properties) => throw new NotSupportedException();
    }
}
