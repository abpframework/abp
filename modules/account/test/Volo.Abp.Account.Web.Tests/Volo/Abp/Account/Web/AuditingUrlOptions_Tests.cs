using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.AspNetCore.Auditing;
using Xunit;

namespace Volo.Abp.Account.Web;

public class AuditingUrlOptions_Tests : AbpAccountWebTestBase
{
    [Fact]
    public void Should_Exclude_The_Password_Reset_Token()
    {
        GetRequiredService<IOptions<AbpAspNetCoreAuditingUrlOptions>>().Value.ExcludedQueryParameters.ShouldContain("resetToken");
    }
}
