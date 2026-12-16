namespace Volo.Abp.Settings;

public class SettingValueWithProvider
{
    public string Name { get; }

    public string? Value { get; }

    public string ProviderName { get; }

    public SettingValueWithProvider(string name, string? value, string providerName)
    {
        Name = name;
        Value = value;
        ProviderName = providerName;
    }
}
