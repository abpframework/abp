using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Volo.Abp.AspNetCore.Auditing;
using Volo.Abp.Auditing;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.Authentication;

public class ChallengeAccountController_Auditing_Tests : AspNetCoreMvcTestBase
{
    private IAuditingStore _auditingStore;

    protected override void ConfigureServices(IServiceCollection services)
    {
        _auditingStore = Substitute.For<IAuditingStore>();
        services.Replace(ServiceDescriptor.Singleton(_auditingStore));
        base.ConfigureServices(services);
    }

    [Fact]
    public async Task Should_Not_Write_The_Return_Url_To_The_Audit_Log()
    {
        GetRequiredService<IOptions<AbpAuditingOptions>>().Value.IsEnabledForGetRequests = true;
        GetRequiredService<IOptions<AbpAspNetCoreAuditingUrlOptions>>().Value.IncludeQuery = true;

        await GetResponseAsync(
            "/api/challenge-account-test/Login?returnUrl=%2Fhome%3Ftoken%3Dsecret&returnUrlHash=%23secret",
            HttpStatusCode.Redirect);

        await _auditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            !x.Url.Contains("secret") &&
            x.Actions.Count == 1 &&
            x.Actions.All(a => a.Parameters.Contains("returnUrlHash") && !a.Parameters.Contains("secret"))));
    }
}
