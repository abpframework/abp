using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.Emailing.Smtp;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;

namespace Volo.Abp.SettingManagement;

/// <summary>
/// When a tenant uses its own SMTP server (its own host, port or SSL setting), the credentials are read only from
/// the tenant's settings, so the credentials of the host's SMTP server are never sent to the tenant's server.
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(ISmtpEmailSenderConfiguration), typeof(IEmailSenderConfiguration), typeof(SmtpEmailSenderConfiguration), typeof(SettingManagementSmtpEmailSenderConfiguration))]
public class SettingManagementSmtpEmailSenderConfiguration : SmtpEmailSenderConfiguration
{
    protected static readonly string[] ServerSettingNames =
    {
        EmailSettingNames.Smtp.Host,
        EmailSettingNames.Smtp.Port,
        EmailSettingNames.Smtp.EnableSsl
    };

    protected ISettingManager SettingManager { get; }

    protected ICurrentTenant CurrentTenant { get; }

    private Guid? _tenantIdOfServerSettings;
    private Dictionary<string, string> _tenantServerSettings;

    public SettingManagementSmtpEmailSenderConfiguration(
        ISettingProvider settingProvider,
        ISettingManager settingManager,
        ICurrentTenant currentTenant)
        : base(settingProvider)
    {
        SettingManager = settingManager;
        CurrentTenant = currentTenant;
    }

    public override async Task<string> GetHostAsync()
    {
        return await GetServerSettingAsync(EmailSettingNames.Smtp.Host);
    }

    public override async Task<int> GetPortAsync()
    {
        return (await GetServerSettingAsync(EmailSettingNames.Smtp.Port)).To<int>();
    }

    public override async Task<bool> GetEnableSslAsync()
    {
        return (await GetServerSettingAsync(EmailSettingNames.Smtp.EnableSsl)).To<bool>();
    }

    public override async Task<string> GetUserNameAsync()
    {
        return await IsUsingTenantSmtpServerAsync()
            ? await GetTenantSettingAsync(EmailSettingNames.Smtp.UserName) ?? string.Empty
            : await base.GetUserNameAsync();
    }

    public override async Task<string> GetPasswordAsync()
    {
        return await IsUsingTenantSmtpServerAsync()
            ? await GetTenantSettingAsync(EmailSettingNames.Smtp.Password) ?? string.Empty
            : await base.GetPasswordAsync();
    }

    public override async Task<string> GetDomainAsync()
    {
        return await IsUsingTenantSmtpServerAsync()
            ? await GetTenantSettingAsync(EmailSettingNames.Smtp.Domain)
            : await base.GetDomainAsync();
    }

    public override async Task<bool> GetUseDefaultCredentialsAsync()
    {
        // The credentials of the application's process are never sent to the SMTP server of a tenant.
        return !await IsUsingTenantSmtpServerAsync() && await base.GetUseDefaultCredentialsAsync();
    }

    protected virtual async Task<bool> IsUsingTenantSmtpServerAsync()
    {
        var tenantServerSettings = await GetTenantServerSettingsAsync();
        return tenantServerSettings != null && tenantServerSettings.Values.Any(value => !value.IsNullOrEmpty());
    }

    protected virtual async Task<string> GetServerSettingAsync(string name)
    {
        var tenantServerSettings = await GetTenantServerSettingsAsync();
        if (tenantServerSettings == null)
        {
            return await GetNotEmptySettingValueAsync(name);
        }

        // A setting that the tenant doesn't set is read from the host, not from the tenant again,
        // so that the server stays the one that the credentials were chosen for.
        var value = tenantServerSettings[name];
        if (value.IsNullOrEmpty())
        {
            value = await SettingManager.GetOrNullGlobalAsync(name);
        }

        if (value.IsNullOrEmpty())
        {
            throw new AbpException($"Setting value for '{name}' is null or empty!");
        }

        return value;
    }

    /// <summary>
    /// The server settings of the tenant are read once per instance, so that the server and the credentials used for
    /// sending an email are decided together, even if the settings change in the meantime.
    /// Returns null when there is no current tenant.
    /// </summary>
    protected virtual async Task<Dictionary<string, string>> GetTenantServerSettingsAsync()
    {
        if (!CurrentTenant.Id.HasValue)
        {
            return null;
        }

        if (_tenantServerSettings == null || _tenantIdOfServerSettings != CurrentTenant.Id)
        {
            var settings = new Dictionary<string, string>();
            foreach (var name in ServerSettingNames)
            {
                settings[name] = await GetTenantSettingAsync(name);
            }

            _tenantServerSettings = settings;
            _tenantIdOfServerSettings = CurrentTenant.Id;
        }

        return _tenantServerSettings;
    }

    protected virtual Task<string> GetTenantSettingAsync(string name)
    {
        return SettingManager.GetOrNullForCurrentTenantAsync(name, fallback: false);
    }
}
