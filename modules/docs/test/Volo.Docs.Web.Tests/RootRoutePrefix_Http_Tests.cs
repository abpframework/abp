using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Xunit;

namespace Volo.Docs;

public class RootRoutePrefix_Http_Tests : AbpWebApplicationFactoryIntegratedTest<DocsWebTestProgram>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseContentRoot(AppContext.BaseDirectory);
        builder.ConfigureServices(services => services.PostConfigure<DocsUiOptions>(options => options.RoutePrefix = "/"));
    }

    [Fact]
    public async Task Should_Redirect_To_The_Decoded_Path()
    {
        var response = await Client.GetAsync("/en/product/1.0.0/Installation%2Fguide");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldBe("/en/product/1.0.0/Installation/guide");
    }

    [Theory]
    [InlineData("/%2Fevil.example/product/1.0.0/Installation")]
    [InlineData("/%2f%2Fevil.example/product/1.0.0/Installation")]
    public async Task Should_Not_Redirect_To_Another_Site(string path)
    {
        var response = await Client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.Location.ShouldBeNull();
    }
}
