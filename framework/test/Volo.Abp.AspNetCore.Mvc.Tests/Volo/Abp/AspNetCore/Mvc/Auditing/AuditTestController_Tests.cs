using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.AspNetCore.Auditing;
using Volo.Abp.Auditing;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Auditing;

public class AuditTestController_Tests : AspNetCoreMvcTestBase
{
    private readonly AbpAuditingOptions _options;
    private IAuditingStore _auditingStore;

    public AuditTestController_Tests()
    {
        _options = ServiceProvider.GetRequiredService<IOptions<AbpAuditingOptions>>().Value;
        _auditingStore = ServiceProvider.GetRequiredService<IAuditingStore>();
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        _auditingStore = Substitute.For<IAuditingStore>();
        services.Replace(ServiceDescriptor.Singleton(_auditingStore));
        base.ConfigureServices(services);
    }

    [Fact]
    public async Task Should_Get_Correct_ServiceName_And_MethodName()
    {
        _options.IsEnabledForGetRequests = true;
        _options.AlwaysLogOnException = false;
        await GetResponseAsync("/api/audit-test/");
        await _auditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.Actions.Any(a => a.ServiceName == typeof(AuditTestController).FullName) &&
            x.Actions.Any(a => a.MethodName == nameof(AuditTestController.Get))));
    }


    [Theory]
    [InlineData("?userId=1&resetToken=secret&email=a%40b.c", "?userId=1&email=a%40b.c")]
    [InlineData("?userId=1&ReturnUrl=%2Fhome%3FresetToken%3Dsecret&returnUrlHash=%23token", "?userId=1")]
    [InlineData("?ResetToken=secret", "")]
    [InlineData("?userId=1&email=a%40b.c", "?userId=1&email=a%40b.c")]
    [InlineData("?reset%54oken=secret&userId=1", "?userId=1")]
    [InlineData("?resetToken=a&userId=1&resetToken=b&resetToken", "?userId=1")]
    public async Task Should_Remove_The_Excluded_Query_Parameters_From_The_Url(string query, string expectedQuery)
    {
        _options.IsEnabledForGetRequests = true;
        var urlOptions = ServiceProvider.GetRequiredService<IOptions<AbpAspNetCoreAuditingUrlOptions>>().Value;
        urlOptions.IncludeQuery = true;
        urlOptions.ExcludedQueryParameters.Add("resetToken");

        await GetResponseAsync("/api/audit-test/" + query);

        await _auditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.Url == "/api/audit-test/" + expectedQuery));
    }

    [Fact]
    public async Task Should_Disable_AuditLog_For_Get_And_Head_Requests()
    {
        _options.IsEnabledForGetRequests = false;
        await GetResponseAsync("api/audit-test/audit-success");
        await _auditingStore.Received().DidNotReceive().SaveAsync(Arg.Any<AuditLogInfo>());

        using (var requestMessage = new HttpRequestMessage(HttpMethod.Head, "api/audit-test/audit-success"))
        {
            var response = await Client.SendAsync(requestMessage);
            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        }

        await _auditingStore.Received().DidNotReceive().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Disable_AuditLog_For_Query_Requests()
    {
        _options.IsEnabledForGetRequests = false;

        using (var requestMessage = new HttpRequestMessage(new HttpMethod("QUERY"), "api/audit-test/audit-success"))
        {
            var response = await Client.SendAsync(requestMessage);
            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        }

        await _auditingStore.Received().DidNotReceive().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Trigger_Middleware_And_AuditLog_Success_For_GetRequests()
    {
        _options.IsEnabledForGetRequests = true;
        _options.AlwaysLogOnException = false;
        await GetResponseAsync("api/audit-test/audit-success");
        await _auditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Trigger_Middleware_And_AuditLog_Success_For_Specified_Requests()
    {
        _options.AlwaysLogOnException = false;
        _options.AlwaysLogSelectors.Add(info => Task.FromResult(info.Url.Contains("api/audit-test/audit-success")));
        await GetResponseAsync("api/audit-test/audit-success");
        await _auditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Trigger_Middleware_And_AuditLog_Exception_Always()
    {
        _options.IsEnabled = true;
        _options.AlwaysLogOnException = true;

        try
        {
            await GetResponseAsync("api/audit-test/audit-fail", System.Net.HttpStatusCode.Forbidden);
        }
        catch { }

        await _auditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Trigger_Middleware_And_AuditLog_Exception_When_Returns_Object()
    {
        _options.IsEnabled = true;
        _options.AlwaysLogOnException = true;

        await GetResponseAsync("api/audit-test/audit-fail-object", System.Net.HttpStatusCode.Forbidden);

        await _auditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Trigger_Middleware_And_AuditLog_Exception_When_Activate_Controller_Failed()
    {
        _options.IsEnabledForGetRequests = true;
        _options.AlwaysLogOnException = true;

        try
        {
            await GetResponseAsync("api/audit-test/audit-activate-failed", System.Net.HttpStatusCode.InternalServerError);
        }
        catch { }

        await _auditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.Exceptions.Any()));
    }

    [Fact]
    public async Task Should_DisableLogActionInfo()
    {
        _options.IsEnabledForGetRequests = true;
        _options.DisableLogActionInfo = true;
        await GetResponseAsync("/api/audit-test/");
        await _auditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.Actions.IsNullOrEmpty()));
    }
}
