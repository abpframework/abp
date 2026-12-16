using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.Settings;

public class SettingValueProviderManager : ISettingValueProviderManager, ISingletonDependency
{
    public List<ISettingValueProvider> Providers => _lazyProviders.Value;

    protected AbpSettingOptions Options { get; }
    protected IServiceProvider ServiceProvider { get; }
    protected ISettingDefinitionManager SettingDefinitionManager { get; }
    protected ISettingEncryptionService SettingEncryptionService { get; }
    private readonly Lazy<List<ISettingValueProvider>> _lazyProviders;

    public SettingValueProviderManager(
        IServiceProvider serviceProvider,
        IOptions<AbpSettingOptions> options,
        ISettingDefinitionManager settingDefinitionManager,
        ISettingEncryptionService settingEncryptionService)
    {

        Options = options.Value;
        ServiceProvider = serviceProvider;
        SettingDefinitionManager = settingDefinitionManager;
        SettingEncryptionService = settingEncryptionService;

        _lazyProviders = new Lazy<List<ISettingValueProvider>>(GetProviders, true);
    }
    
    protected virtual List<ISettingValueProvider> GetProviders()
    {
        var providers = Options
            .ValueProviders
            .Select(type => (ServiceProvider.GetRequiredService(type) as ISettingValueProvider)!)
            .ToList();
        
        var multipleProviders = providers.GroupBy(p => p.Name).FirstOrDefault(x => x.Count() > 1);
        if(multipleProviders != null)
        {
            throw new AbpException($"Duplicate setting value provider name detected: {multipleProviders.Key}. Providers:{Environment.NewLine}{multipleProviders.Select(p => p.GetType().FullName!).JoinAsString(Environment.NewLine)}");
        }

        return providers;
    }

    public virtual Task<SettingValueWithProvider?> GetOrNullWithProviderAsync(string name)
    {
        return GetOrNullWithProviderAsync(name, Enumerable.Reverse(Providers));
    }

    public virtual Task<SettingValueWithProvider?> GetOrNullWithProviderAsync(string name, string providerName, bool fallback = true)
    {
        var providers = Enumerable.Reverse(Providers).SkipWhile(p => p.Name != providerName);
        return GetOrNullWithProviderAsync(name, fallback ? providers : providers.Take(1));
    }

    protected virtual async Task<SettingValueWithProvider?> GetOrNullWithProviderAsync(string name, IEnumerable<ISettingValueProvider> providers)
    {
        var setting = await SettingDefinitionManager.GetOrNullAsync(name);
        if (setting == null)
        {
            return null;
        }

        foreach (var provider in providers)
        {
            if (setting.Providers.Any() && !setting.Providers.Contains(provider.Name))
            {
                continue;
            }

            var value = await provider.GetOrNullAsync(setting);
            if (value != null)
            {
                return new SettingValueWithProvider(
                    name,
                    setting.IsEncrypted ? SettingEncryptionService.Decrypt(setting, value) : value,
                    provider.Name);
            }
        }

        return null;
    }
}
