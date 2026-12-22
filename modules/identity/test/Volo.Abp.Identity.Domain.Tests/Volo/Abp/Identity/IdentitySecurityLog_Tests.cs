using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Guids;
using Volo.Abp.SecurityLog;
using Xunit;

namespace Volo.Abp.Identity;

public class IdentitySecurityLog_Tests : AbpIdentityDomainTestBase
{
    private readonly IGuidGenerator _guidGenerator;

    public IdentitySecurityLog_Tests()
    {
        _guidGenerator = GetRequiredService<IGuidGenerator>();
    }

    [Fact]
    public void Should_Set_Default_Values_Of_Extra_Properties()
    {
        var securityLog = new IdentitySecurityLog(_guidGenerator, new SecurityLogInfo());

        securityLog.GetProperty<string>(AbpIdentityDomainTestModule.SecurityLogTestPropertyName).ShouldBe("Test-Default");
    }

    [Fact]
    public void Should_Keep_Given_Extra_Properties()
    {
        var securityLogInfo = new SecurityLogInfo();
        securityLogInfo.ExtraProperties[AbpIdentityDomainTestModule.SecurityLogTestPropertyName] = "Test-Value";

        var securityLog = new IdentitySecurityLog(_guidGenerator, securityLogInfo);

        securityLog.GetProperty<string>(AbpIdentityDomainTestModule.SecurityLogTestPropertyName).ShouldBe("Test-Value");
    }
}
