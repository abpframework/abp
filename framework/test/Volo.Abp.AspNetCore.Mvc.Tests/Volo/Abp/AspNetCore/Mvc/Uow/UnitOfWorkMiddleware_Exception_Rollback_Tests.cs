using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.AspNetCore.Uow;
using Volo.Abp.Http;
using Volo.Abp.Json;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Uow;

public class UnitOfWorkMiddleware_Exception_Rollback_Tests : AspNetCoreMvcTestBase
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IUnitOfWork, TestUnitOfWork>());
    }

    [Fact]
    public async Task Should_Rollback_Transaction_For_Handled_Exceptions()
    {
        var result = await GetResponseAsObjectAsync<RemoteServiceErrorResponse>("/api/unitofwork-test/HandledException", HttpStatusCode.Forbidden);
        result.Error.ShouldNotBeNull();
        result.Error.Message.ShouldBe("This is a sample exception!");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_Not_Rollback_With_The_Canceled_Token_Of_An_Aborted_Request(bool useMiddleware)
    {
        if (!useMiddleware)
        {
            ServiceProvider.GetRequiredService<IOptions<AbpAspNetCoreUnitOfWorkOptions>>().Value.IgnoredUrls.Add("/api/unitofwork-test/ExceptionAfterRequestAborted");
        }

        await Client.GetAsync("/api/unitofwork-test/ExceptionAfterRequestAborted");

        ServiceProvider.GetRequiredService<TestUnitOfWorkConfig>().RollbackTokenCanceled.ShouldBe(false);
    }

    [Fact]
    public async Task Should_Not_Rollback_With_The_Canceled_Token_When_Saving_Changes_Is_Canceled()
    {
        await Client.GetAsync("/api/unitofwork-test/RequestAborted");

        ServiceProvider.GetRequiredService<TestUnitOfWorkConfig>().RollbackTokenCanceled.ShouldBe(false);
    }

    [Fact]
    public async Task Should_Gracefully_Handle_Exceptions_On_Complete()
    {
        var response = await GetResponseAsync("/api/unitofwork-test/ExceptionOnComplete", HttpStatusCode.Forbidden);

        response.Headers.GetValues(AbpHttpConsts.AbpErrorFormat).FirstOrDefault().ShouldBe("true");

        var resultAsString = await response.Content.ReadAsStringAsync();

        var result = ServiceProvider.GetRequiredService<IJsonSerializer>().Deserialize<RemoteServiceErrorResponse>(resultAsString);

        result.Error.ShouldNotBeNull();
        result.Error.Message.ShouldBe(TestUnitOfWorkConfig.ExceptionOnCompleteMessage);
    }

    [Fact]
    public async Task Should_Return_The_Error_When_Completing_Fails_After_An_Object_Result_Without_The_Middleware()
    {
        const string url = "/api/unitofwork-test/ObjectResultExceptionOnComplete";

        // The request runs as if the pipeline only had app.UseAbpExceptionHandling().
        ServiceProvider.GetRequiredService<IOptions<AbpAspNetCoreUnitOfWorkOptions>>().Value.IgnoredUrls.Add(url);

        var result = await GetResponseAsObjectAsync<RemoteServiceErrorResponse>(url, HttpStatusCode.Forbidden);

        result.Error.ShouldNotBeNull();
        result.Error.Message.ShouldBe(TestUnitOfWorkConfig.ExceptionOnCompleteMessage);
    }
}
