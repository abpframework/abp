using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.Emailing.Smtp;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;
using Volo.Abp.Users;

namespace Volo.Abp.SettingManagement;

/// <summary>
/// When a tenant uses its own SMTP server (its own host, port or SSL setting, for the tenant or the current user),
/// the credentials are read only from the settings of the tenant and the current user,
/// so the credentials of the host's SMTP server are never sent to the tenant's server.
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

    protected ICurrentUser CurrentUser { get; }

    private Guid? _tenantIdOfServerSettings;
    private Guid? _userIdOfServerSettings;
    private Dictionary<string, string> _tenantServerSettings;
    private string _ownSmtpServerProviderName;

    public SettingManagementSmtpEmailSenderConfiguration(
        ISettingProvider settingProvider,
        ISettingManager settingManager,
        ICurrentTenant currentTenant,
        ICurrentUser currentUser)
        : base(settingProvider)
    {
        SettingManager = settingManager;
        CurrentTenant = currentTenant;
        CurrentUser = currentUser;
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
            ? await GetOwnSmtpServerSettingAsync(EmailSettingNames.Smtp.UserName) ?? string.Empty
            : await base.GetUserNameAsync();
    }

    public override async Task<string> GetPasswordAsync()
    {
        return await IsUsingTenantSmtpServerAsync()
            ? await GetOwnSmtpServerSettingAsync(EmailSettingNames.Smtp.Password) ?? string.Empty
            : await base.GetPasswordAsync();
    }

    public override async Task<string> GetDomainAsync()
    {
        return await IsUsingTenantSmtpServerAsync()
            ? await GetOwnSmtpServerSettingAsync(EmailSettingNames.Smtp.Domain)
            : await base.GetDomainAsync();
    }

    public override async Task<bool> GetUseDefaultCredentialsAsync()
    {
        // The credentials of the application's process are never sent to the SMTP server of a tenant.
        return !await IsUsingTenantSmtpServerAsync() && await base.GetUseDefaultCredentialsAsync();
    }

    protected virtual async Task<bool> IsUsingTenantSmtpServerAsync()
    {
        return await GetOwnSmtpServerProviderNameAsync() != null;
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
    /// Returns the setting provider (the current user or the current tenant) that sets its own SMTP server,
    /// or null when the host's SMTP server is used. The credentials are read only from this provider.
    /// </summary>
    protected virtual async Task<string> GetOwnSmtpServerProviderNameAsync()
    {
        // The provider belongs to the cached server settings, so it is only used together with them.
        return await GetTenantServerSettingsAsync() == null ? null : _ownSmtpServerProviderName;
    }

    protected virtual Task<string> GetOwnSmtpServerSettingAsync(string name)
    {
        return _ownSmtpServerProviderName == UserSettingValueProvider.ProviderName
            ? SettingManager.GetOrNullForCurrentUserAsync(name, fallback: false)
            : SettingManager.GetOrNullForCurrentTenantAsync(name, fallback: false);
    }

    /// <summary>
    /// The server settings of the tenant and the current user are read once per instance, so that the server and
    /// the credentials used for sending an email are decided together, even if the settings change in the meantime.
    /// A value of the current user is used before the value of the tenant. Returns null when there is no current tenant.
    /// </summary>
    protected virtual async Task<Dictionary<string, string>> GetTenantServerSettingsAsync()
    {
        if (!CurrentTenant.Id.HasValue)
        {
            return null;
        }

        if (_tenantServerSettings == null || _tenantIdOfServerSettings != CurrentTenant.Id || _userIdOfServerSettings != CurrentUser.Id)
        {
            var userSettings = new Dictionary<string, string>();
            var tenantSettings = new Dictionary<string, string>();
            foreach (var name in ServerSettingNames)
            {
                userSettings[name] = CurrentUser.Id.HasValue
                    ? await SettingManager.GetOrNullForCurrentUserAsync(name, fallback: false)
                    : null;
                tenantSettings[name] = await SettingManager.GetOrNullForCurrentTenantAsync(name, fallback: false);
            }

            _ownSmtpServerProviderName = userSettings.Values.Any(value => !value.IsNullOrEmpty())
                ? UserSettingValueProvider.ProviderName
                : tenantSettings.Values.Any(value => !value.IsNullOrEmpty())
                    ? TenantSettingValueProvider.ProviderName
                    : null;
            _tenantServerSettings = ServerSettingNames.ToDictionary(
                name => name,
                name => userSettings[name].IsNullOrEmpty() ? tenantSettings[name] : userSettings[name]);
            _tenantIdOfServerSettings = CurrentTenant.Id;
            _userIdOfServerSettings = CurrentUser.Id;
        }

        return _tenantServerSettings;
    }
}
