using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Xunit;

namespace Volo.Docs;

public class DocumentVersion_Http_Tests : AbpWebApplicationFactoryIntegratedTest<DocsWebTestProgram>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseContentRoot(AppContext.BaseDirectory);
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1.0.0-rc.1")]
    [InlineData("1.0.0+build.5")]
    public async Task Should_Render_Normal_Unlisted_Versions(string version)
    {
        var response = await Client.GetAsync("/documents/en/product/" + Uri.EscapeDataString(version) + "/Installation");
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        html.ShouldContain("Run the installer for version " + version);
        html.ShouldContain("https://downloads.example.com/product/" + version + "/");
    }

    [Fact]
    public async Task Should_Not_Redirect_When_Only_The_Query_String_Is_Encoded()
    {
        var response = await Client.GetAsync("/documents/en/product/1.0.0/Installation?q=a%20b");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Installation%2Fguide?q=a%20b", "/documents/en/abp/1.0.0/Installation/guide?q=a%20b")]
    [InlineData("Installation%2F%E2%80%A6?q=a%26b", "/documents/en/abp/1.0.0/Installation/%E2%80%A6?q=a%26b")]
    public async Task Should_Redirect_Once_To_The_Decoded_Path(string documentAndQuery, string expectedLocation)
    {
        var response = await Client.GetAsync("/documents/en/abp/1.0.0/" + documentAndQuery);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location!.OriginalString;
        location.ShouldBe(expectedLocation);

        var redirectedResponse = await Client.GetAsync(location);
        redirectedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Sample%E3%80%82?q=a%20b")]
    [InlineData("Sample%3F")]
    public async Task Should_Return_To_The_Same_Document_After_Switching_The_Culture(string documentAndQuery)
    {
        var url = "/documents/tr/abp/latest/" + documentAndQuery;
        var response = await Client.GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldStartWith("/Abp/Languages/Switch?");

        var switchResponse = await Client.GetAsync(response.Headers.Location.OriginalString);

        switchResponse.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        switchResponse.Headers.Location!.OriginalString.ShouldBe(url);
    }

    [Fact]
    public async Task Should_Encode_Non_Ascii_Characters_When_Removing_The_Index_Suffix()
    {
        var response = await Client.GetAsync("/documents/en/product/1.0.0/Sample%E3%80%82/Index");

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location!.OriginalString.ShouldEndWith("/documents/en/product/1.0.0/Sample%E3%80%82");
    }

    [Fact]
    public async Task Should_Not_Decode_The_Path_Twice()
    {
        var response = await Client.GetAsync("/documents/en/product/1.0.0/Installation%2541");

        response.Headers.Location.ShouldBeNull();
    }

    [Theory]
    [InlineData("1.0.0<img src=x onerror=alert(document.domain)>")]
    [InlineData("[x](javascript:alert(document.domain))")]
    [InlineData("1.0.0\" onmouseover=alert(1) x=\"")]
    [InlineData("1.0.0\n")]
    public async Task Should_Redirect_Unsafe_Unlisted_Versions(string version)
    {
        var response = await Client.GetAsync("/documents/en/product/" + Uri.EscapeDataString(version) + "/Installation");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldContain("/latest/");
    }
}
