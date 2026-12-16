using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Emailing;
using Volo.Abp.Emailing.Smtp;
using Volo.Abp.Features;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Volo.Abp.SettingManagement;

public class EmailSettingsAppService_Tests : SettingsTestBase
{
    private readonly ISettingManager _settingManager;
    private readonly ICurrentTenant _currentTenant;

    public EmailSettingsAppService_Tests()
    {
        _settingManager = GetRequiredService<ISettingManager>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        base.AfterAddApplication(services);

        services.AddAlwaysAllowAuthorization();
        services.AddTransient<EmailSettingsEnabledFeatureValueProvider>();
        services.Configure<AbpFeatureOptions>(options => options.ValueProviders.Add<EmailSettingsEnabledFeatureValueProvider>());
    }

    [Fact]
    public async Task Saving_The_Settings_Should_Keep_The_Host_Default_Credentials_When_The_Tenant_Only_Turns_On_Ssl()
    {
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.Host, "smtp.host.com");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.EnableSsl, "false");
        await _settingManager.SetGlobalAsync(EmailSettingNames.Smtp.UseDefaultCredentials, "true");

        using (_currentTenant.Change(Guid.NewGuid()))
        {
            await _settingManager.SetForCurrentTenantAsync(EmailSettingNames.Smtp.EnableSsl, "true");
            var appService = GetRequiredService<IEmailSettingsAppService>();

            var settings = await appService.GetAsync();
            settings.SmtpUseDefaultCredentials.ShouldBeTrue();

            await appService.UpdateAsync(new UpdateEmailSettingsDto
            {
                SmtpHost = settings.SmtpHost,
                SmtpPort = settings.SmtpPort,
                SmtpUserName = settings.SmtpUserName,
                SmtpDomain = settings.SmtpDomain,
                SmtpEnableSsl = settings.SmtpEnableSsl,
                SmtpUseDefaultCredentials = settings.SmtpUseDefaultCredentials,
                DefaultFromAddress = "noreply@abp.io",
                DefaultFromDisplayName = "ABP"
            });

            var smtpSettings = await SmtpEmailSenderConfiguration_Tests.ReadSettingsAsync(GetRequiredService<ISmtpEmailSenderConfiguration>());
            smtpSettings.Host.ShouldBe("smtp.host.com");
            smtpSettings.EnableSsl.ShouldBeTrue();
            smtpSettings.UseDefaultCredentials.ShouldBeTrue();
        }
    }

    private class EmailSettingsEnabledFeatureValueProvider : IFeatureValueProvider
    {
        public string Name => "EmailSettingsEnabled";

        public Task<string> GetOrNullAsync(FeatureDefinition feature)
        {
            return Task.FromResult(feature.Name is SettingManagementFeatures.Enable or SettingManagementFeatures.AllowChangingEmailSettings ? "true" : null);
        }
    }
}
