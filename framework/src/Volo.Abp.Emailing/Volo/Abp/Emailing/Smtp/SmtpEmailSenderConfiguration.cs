using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;

namespace Volo.Abp.Emailing.Smtp;

/// <summary>
/// Implementation of <see cref="ISmtpEmailSenderConfiguration"/> that reads settings
/// from <see cref="ISettingProvider"/>.
/// </summary>
public class SmtpEmailSenderConfiguration : EmailSenderConfiguration, ISmtpEmailSenderConfiguration, ITransientDependency
{
    protected ISettingValueProviderManager SettingValueProviderManager { get; }

    public SmtpEmailSenderConfiguration(ISettingProvider settingProvider, ISettingValueProviderManager settingValueProviderManager)
        : base(settingProvider)
    {
        SettingValueProviderManager = settingValueProviderManager;
    }

    public Task<string> GetHostAsync()
    {
        return GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.Host);
    }

    public async Task<int> GetPortAsync()
    {
        return (await GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.Port)).To<int>();
    }

    public async Task<string> GetUserNameAsync()
    {
        var owner = await FindServerOwnerAsync();
        return owner == null
            ? await GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.UserName)
            : (await SettingValueProviderManager.GetOrNullWithProviderAsync(EmailSettingNames.Smtp.UserName, owner, fallback: false))?.Value ?? string.Empty;
    }

    public async Task<string> GetPasswordAsync()
    {
        var owner = await FindServerOwnerAsync();
        return owner == null
            ? await GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.Password)
            : (await SettingValueProviderManager.GetOrNullWithProviderAsync(EmailSettingNames.Smtp.Password, owner, fallback: false))?.Value ?? string.Empty;
    }

    public async Task<string?> GetDomainAsync()
    {
        var owner = await FindServerOwnerAsync();
        return owner == null
            ? await SettingProvider.GetOrNullAsync(EmailSettingNames.Smtp.Domain)
            : (await SettingValueProviderManager.GetOrNullWithProviderAsync(EmailSettingNames.Smtp.Domain, owner, fallback: false))?.Value;
    }

    public async Task<bool> GetEnableSslAsync()
    {
        return (await GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.EnableSsl)).To<bool>();
    }

    public async Task<bool> GetUseDefaultCredentialsAsync()
    {
        return await FindServerOwnerAsync() == null &&
               (await GetNotEmptySettingValueAsync(EmailSettingNames.Smtp.UseDefaultCredentials)).To<bool>();
    }

    protected virtual async Task<string?> FindServerOwnerAsync()
    {
        var server = await SettingValueProviderManager.GetOrNullWithProviderAboveAsync(EmailSettingNames.Smtp.Host, GlobalSettingValueProvider.ProviderName) ??
                     await SettingValueProviderManager.GetOrNullWithProviderAboveAsync(EmailSettingNames.Smtp.Port, GlobalSettingValueProvider.ProviderName);
        return server?.ProviderName;
    }
}
