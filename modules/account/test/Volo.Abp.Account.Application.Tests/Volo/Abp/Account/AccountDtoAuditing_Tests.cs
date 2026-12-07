using Shouldly;
using Volo.Abp.Auditing;
using Xunit;

namespace Volo.Abp.Account;

public class AccountDtoAuditing_Tests : AbpAccountApplicationTestBase
{
    [Fact]
    public void Should_Not_Write_The_Password_Reset_Token_To_The_Audit_Log()
    {
        var serializer = GetRequiredService<IAuditSerializer>();

        serializer.Serialize(new VerifyPasswordResetTokenInput { ResetToken = "secret-value" }).ShouldNotContain("secret-value");
        serializer.Serialize(new ResetPasswordDto { ResetToken = "secret-value", Password = "secret-value" }).ShouldNotContain("secret-value");
    }
}
