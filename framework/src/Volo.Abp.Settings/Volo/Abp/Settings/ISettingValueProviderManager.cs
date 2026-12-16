using System.Collections.Generic;
using System.Threading.Tasks;

namespace Volo.Abp.Settings;

public interface ISettingValueProviderManager
{
    List<ISettingValueProvider> Providers { get; }

    Task<SettingValueWithProvider?> GetOrNullWithProviderAsync(string name);

    Task<SettingValueWithProvider?> GetOrNullWithProviderAsync(string name, string providerName, bool fallback = true);
}
