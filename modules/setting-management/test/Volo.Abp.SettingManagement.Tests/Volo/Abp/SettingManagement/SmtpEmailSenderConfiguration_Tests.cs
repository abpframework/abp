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

public class SmtpEmailSenderConfiguration_Tests : SettingsTestBase
{
    private readonly ISettingManager _settingManager;
    private readonly ISmtpEmailSenderConfiguration _smtpConfiguration;
    private readonly ICurrentTenant _currentTenant;

    public SmtpEmailSenderConfiguration_Tests()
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
    public async Task Should_Use_The_Host_Credentials_When_The_Tenant_Only_Turns_On_The_SSL_Of_The_Host_SMTP_Server()
    {
        await SetHostSmtpAccountAsync();
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.EnableSsl, "false");

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.EnableSsl, "true");

            var settings = await ReadSettingsAsync(GetRequiredService<ISmtpEmailSenderConfiguration>());

            settings.Host.ShouldBe("smtp.host.com");
            settings.EnableSsl.ShouldBeTrue();
            settings.UserName.ShouldBe("host-user");
            settings.Password.ShouldBe("host-password");
        }
    }

    [Fact]
    public async Task Should_Return_The_Server_With_Its_Credentials()
    {
        await SetHostSmtpAccountAsync();

        var hostSettings = await ReadSettingsAsync(_smtpConfiguration);
        hostSettings.Host.ShouldBe("smtp.host.com");
        hostSettings.UserName.ShouldBe("host-user");
        hostSettings.Password.ShouldBe("host-password");

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            var inheritedSettings = await ReadSettingsAsync(_smtpConfiguration);
            inheritedSettings.Host.ShouldBe("smtp.host.com");
            inheritedSettings.UserName.ShouldBe("host-user");
            inheritedSettings.Password.ShouldBe("host-password");

            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.Host, "smtp.tenant.com");
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.UseDefaultCredentials, "true");

            var tenantSettings = await ReadSettingsAsync(_smtpConfiguration);
            tenantSettings.Host.ShouldBe("smtp.tenant.com");
            tenantSettings.UseDefaultCredentials.ShouldBeFalse();
            tenantSettings.UserName.ShouldBeNullOrEmpty();
            tenantSettings.Password.ShouldBeNullOrEmpty();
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

    [Fact]
    public async Task Should_Not_Use_The_Host_Credentials_For_The_SMTP_Server_Of_A_User_Of_The_Host()
    {
        await SetHostSmtpAccountAsync();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString())
        }, "Test"));

        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(principal))
        {
            (await ReadSettingsAsync(_smtpConfiguration)).UserName.ShouldBe("host-user");

            await _settingManager.SetForCurrentUserAsync(EmailSettingNames.Smtp.Port, "2525");

            var settings = await ReadSettingsAsync(_smtpConfiguration);
            settings.Host.ShouldBe("smtp.host.com");
            settings.Port.ShouldBe(2525);
            settings.UserName.ShouldBeNullOrEmpty();
            settings.Password.ShouldBeNullOrEmpty();
        }

        (await ReadSettingsAsync(_smtpConfiguration)).Password.ShouldBe("host-password");
    }

    internal static async Task<SmtpSettings> ReadSettingsAsync(ISmtpEmailSenderConfiguration configuration)
    {
        var settings = new SmtpSettings(
            await configuration.GetHostAsync(),
            await configuration.GetPortAsync(),
            await configuration.GetEnableSslAsync(),
            await configuration.GetUseDefaultCredentialsAsync());

        return settings.UseDefaultCredentials
            ? settings
            : settings with { UserName = await configuration.GetUserNameAsync(), Password = await configuration.GetPasswordAsync() };
    }

    internal record SmtpSettings(string Host, int Port, bool EnableSsl, bool UseDefaultCredentials)
    {
        public string UserName { get; init; }

        public string Password { get; init; }
    }

    private async Task SetHostSmtpAccountAsync()
    {
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Host, "smtp.host.com");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UserName, "host-user");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Password, "host-password");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UseDefaultCredentials, "false");
    }
}
