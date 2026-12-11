using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Emailing;
using Volo.Abp.Emailing.Smtp;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Volo.Abp.SettingManagement;

public class SettingManagementSmtpEmailSenderConfiguration_Tests : SettingsTestBase
{
    private readonly ISettingManager _settingManager;
    private readonly ISmtpEmailSenderConfiguration _smtpConfiguration;
    private readonly ICurrentTenant _currentTenant;

    public SettingManagementSmtpEmailSenderConfiguration_Tests()
    {
        _settingManager = GetRequiredService<ISettingManager>();
        _smtpConfiguration = GetRequiredService<ISmtpEmailSenderConfiguration>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
    }

    [Fact]
    public async Task Should_Not_Use_The_Host_Credentials_For_The_SMTP_Server_Of_A_Tenant()
    {
        await SetHostSmtpAccountAsync();
        var tenantId = Guid.NewGuid();

        using (_currentTenant.Change(tenantId))
        {
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Host, "smtp.tenant.com");

            (await _smtpConfiguration.GetHostAsync()).ShouldBe("smtp.tenant.com");
            (await _smtpConfiguration.GetUserNameAsync()).ShouldBeEmpty();
            (await _smtpConfiguration.GetPasswordAsync()).ShouldBeEmpty();
            (await _smtpConfiguration.GetDomainAsync()).ShouldBeNull();
            (await _smtpConfiguration.GetUseDefaultCredentialsAsync()).ShouldBeFalse();

            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.UserName, "tenant-user");
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Password, "tenant-password");

            (await _smtpConfiguration.GetUserNameAsync()).ShouldBe("tenant-user");
            (await _smtpConfiguration.GetPasswordAsync()).ShouldBe("tenant-password");

            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.UseDefaultCredentials, "true");
            (await _smtpConfiguration.GetUseDefaultCredentialsAsync()).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Should_Use_The_Host_Credentials_When_The_Tenant_Uses_The_Host_SMTP_Server()
    {
        await SetHostSmtpAccountAsync();

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            (await _smtpConfiguration.GetHostAsync()).ShouldBe("smtp.host.com");
            (await _smtpConfiguration.GetUserNameAsync()).ShouldBe("host-user");
            (await _smtpConfiguration.GetPasswordAsync()).ShouldBe("host-password");
        }

        (await _smtpConfiguration.GetUserNameAsync()).ShouldBe("host-user");
        (await _smtpConfiguration.GetPasswordAsync()).ShouldBe("host-password");
    }

    [Theory]
    [InlineData(EmailSettingNames.Smtp.Port, "2525")]
    [InlineData(EmailSettingNames.Smtp.EnableSsl, "false")]
    public async Task Should_Not_Use_The_Host_Credentials_When_The_Tenant_Changes_The_Connection(string name, string value)
    {
        await SetHostSmtpAccountAsync();
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.EnableSsl, "true");

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            await _settingManager.SetForCurrentTenantAsync(name, value);
            var configuration = GetRequiredService<ISmtpEmailSenderConfiguration>();

            (await configuration.GetHostAsync()).ShouldBe("smtp.host.com");
            (await configuration.GetUserNameAsync()).ShouldBeEmpty();
            (await configuration.GetPasswordAsync()).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Should_Use_The_Server_That_The_Credentials_Were_Chosen_For()
    {
        await SetHostSmtpAccountAsync();

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            var configuration = GetRequiredService<ISmtpEmailSenderConfiguration>();
            (await configuration.GetUserNameAsync()).ShouldBe("host-user");

            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Host, "smtp.tenant.com");

            (await configuration.GetHostAsync()).ShouldBe("smtp.host.com");
            (await configuration.GetPasswordAsync()).ShouldBe("host-password");
            (await GetRequiredService<ISmtpEmailSenderConfiguration>().GetHostAsync()).ShouldBe("smtp.tenant.com");
        }
    }

    [Fact]
    public async Task Should_Use_The_SMTP_Settings_Of_The_Current_User_Without_The_Host_Or_Tenant_Credentials()
    {
        await SetHostSmtpAccountAsync();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.TenantId, tenantId.ToString())
        }, "Test"));

        using (_currentTenant.Change(tenantId))
        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(principal))
        {
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.UserName, "tenant-user");
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Password, "tenant-password");
            await _settingManager.SetForCurrentUserAsync(EmailSettingNames.Smtp.Port, "2525");

            var configuration = GetRequiredService<ISmtpEmailSenderConfiguration>();
            (await configuration.GetHostAsync()).ShouldBe("smtp.host.com");
            (await configuration.GetPortAsync()).ShouldBe(2525);
            (await configuration.GetUserNameAsync()).ShouldBeEmpty();
            (await configuration.GetPasswordAsync()).ShouldBeEmpty();

            await _settingManager.SetForCurrentUserAsync(EmailSettingNames.Smtp.UserName, "user-name");
            await _settingManager.SetForCurrentUserAsync(EmailSettingNames.Smtp.Password, "user-password");

            configuration = GetRequiredService<ISmtpEmailSenderConfiguration>();
            (await configuration.GetUserNameAsync()).ShouldBe("user-name");
            (await configuration.GetPasswordAsync()).ShouldBe("user-password");
        }
    }

    [Fact]
    public async Task Should_Keep_The_Server_And_The_Credentials_Together_When_The_Tenant_Changes()
    {
        await SetHostSmtpAccountAsync();
        var tenantId = Guid.NewGuid();
        using (_currentTenant.Change(tenantId))
        {
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Host, "smtp.tenant.com");
        }

        var configuration = GetRequiredService<ISmtpEmailSenderConfiguration>();
        using (_currentTenant.Change(tenantId))
        {
            (await configuration.GetHostAsync()).ShouldBe("smtp.tenant.com");
        }

        using (_currentTenant.Change(null))
        {
            (await configuration.GetHostAsync()).ShouldBe("smtp.host.com");
            (await configuration.GetPasswordAsync()).ShouldBe("host-password");
        }

        using (_currentTenant.Change(tenantId))
        {
            (await configuration.GetHostAsync()).ShouldBe("smtp.tenant.com");
            (await configuration.GetUserNameAsync()).ShouldBeEmpty();
            (await configuration.GetPasswordAsync()).ShouldBeEmpty();
        }
    }

    private async Task SetHostSmtpAccountAsync()
    {
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Host, "smtp.host.com");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UserName, "host-user");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Password, "host-password");
    }
}
