using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;
using Volo.Abp.AspNetCore.Components.Web.Extensibility;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.AspNetCore.Components.Server.Extensibility;

public class BlazorServerLookupApiRequestService_Tests : AbpIntegratedTest<AbpAspNetCoreComponentsServerTestModule>, IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _cookies = new();
    private WebApplication _server = default!;

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.Replace(ServiceDescriptor.Transient<NavigationManager>(_ => new TestNavigationManager(_server.Urls.Single() + "/")));
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        // Renews the authentication cookie of the current user on every request.
        _server = builder.Build();
        _server.Run(context =>
        {
            _cookies.Enqueue(context.Request.Headers.Cookie.ToString());
            context.Response.Cookies.Append("auth", context.Request.Cookies["auth"] + "-renewed");
            return Task.CompletedTask;
        });

        await _server.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task Should_Only_Send_The_Cookies_Of_The_Current_User()
    {
        await SendAsync("auth=alice");
        await SendAsync("auth=bob");

        _cookies.ShouldBe(["auth=alice", "auth=bob"]);
    }

    private async Task SendAsync(string cookie)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Cookie = cookie;
        GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        await GetRequiredService<ILookupApiRequestService>().SendAsync("/lookup");
    }

    private class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string baseUri)
        {
            Initialize(baseUri, baseUri);
        }
    }
}
