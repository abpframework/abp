using System.Threading.Tasks;
using JetBrains.Annotations;

namespace Volo.Abp.Settings;

public static class SettingValueProviderManagerExtensions
{
    public static async Task<SettingValueWithProvider?> GetOrNullWithProviderAboveAsync(
        [NotNull] this ISettingValueProviderManager settingValueProviderManager,
        [NotNull] string name,
        [NotNull] string providerName)
    {
        Check.NotNull(settingValueProviderManager, nameof(settingValueProviderManager));
        Check.NotNull(name, nameof(name));
        Check.NotNull(providerName, nameof(providerName));

        var value = await settingValueProviderManager.GetOrNullWithProviderAsync(name);
        if (value == null)
        {
            return null;
        }

        var valueFromProvider = await settingValueProviderManager.GetOrNullWithProviderAsync(name, providerName);
        return value.ProviderName != valueFromProvider?.ProviderName ? value : null;
    }
}
