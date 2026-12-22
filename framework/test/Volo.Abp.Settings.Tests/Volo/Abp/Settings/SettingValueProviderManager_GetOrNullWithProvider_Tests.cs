using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.Settings;

public class SettingValueProviderManager_GetOrNullWithProvider_Tests : AbpIntegratedTest<AbpSettingsTestModule>
{
    private readonly ISettingValueProviderManager _manager;
    private readonly InMemorySettingStore _settingStore = new();
    private readonly TestTenantSettingValueProvider _tenantProvider = new();

    public SettingValueProviderManager_GetOrNullWithProvider_Tests()
    {
        _manager = GetRequiredService<ISettingValueProviderManager>();
    }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton<ISettingStore>(_settingStore);
        services.AddSingleton(_tenantProvider);
        services.Configure<AbpSettingOptions>(options => options.ValueProviders.Add<TestTenantSettingValueProvider>());
    }

    [Fact]
    public async Task Should_Get_The_Current_Value_With_Its_Provider()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");
        _tenantProvider.Values[TestSettingNames.TestSettingWithoutDefaultValue] = "tenant-value";

        var value = await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue);

        value.ShouldNotBeNull();
        value.Name.ShouldBe(TestSettingNames.TestSettingWithoutDefaultValue);
        value.Value.ShouldBe("tenant-value");
        value.ProviderName.ShouldBe(TestTenantSettingValueProvider.ProviderName);
    }

    [Fact]
    public async Task Should_Fall_Back_To_The_Lower_Providers()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");

        var globalValue = await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue);
        globalValue.ShouldNotBeNull();
        globalValue.Value.ShouldBe("global-value");
        globalValue.ProviderName.ShouldBe(GlobalSettingValueProvider.ProviderName);

        var defaultValue = await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithDefaultValue);
        defaultValue.ShouldNotBeNull();
        defaultValue.Value.ShouldBe("default-value");
        defaultValue.ProviderName.ShouldBe(DefaultValueSettingValueProvider.ProviderName);
    }

    [Fact]
    public async Task Should_Get_Null_If_No_Provider_Sets_The_Setting()
    {
        (await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Start_From_The_Given_Provider()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");
        _tenantProvider.Values[TestSettingNames.TestSettingWithoutDefaultValue] = "tenant-value";

        var value = await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName);

        value.ShouldNotBeNull();
        value.Value.ShouldBe("global-value");
        value.ProviderName.ShouldBe(GlobalSettingValueProvider.ProviderName);
    }

    [Fact]
    public async Task Should_Read_Only_The_Given_Provider_Without_Fallback()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");

        (await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue, TestTenantSettingValueProvider.ProviderName, fallback: false))
            .ShouldBeNull();

        (await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue, TestTenantSettingValueProvider.ProviderName))
            .Value.ShouldBe("global-value");
    }

    [Fact]
    public async Task Should_Get_The_Value_Only_When_It_Comes_From_A_Provider_Above_The_Given_One()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");

        (await _manager.GetOrNullWithProviderAboveAsync(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName)).ShouldBeNull();
        (await _manager.GetOrNullWithProviderAboveAsync(TestSettingNames.TestSettingWithDefaultValue, GlobalSettingValueProvider.ProviderName)).ShouldBeNull();

        _tenantProvider.Values[TestSettingNames.TestSettingWithoutDefaultValue] = "tenant-value";

        var value = await _manager.GetOrNullWithProviderAboveAsync(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName);
        value.ShouldNotBeNull();
        value.Value.ShouldBe("tenant-value");
        value.ProviderName.ShouldBe(TestTenantSettingValueProvider.ProviderName);

        (await _manager.GetOrNullWithProviderAboveAsync(TestSettingNames.TestSettingWithoutDefaultValue, TestTenantSettingValueProvider.ProviderName)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Get_Null_For_An_Undefined_Setting()
    {
        (await _manager.GetOrNullWithProviderAsync("UndefinedSetting")).ShouldBeNull();
        (await _manager.GetOrNullWithProviderAsync("UndefinedSetting", GlobalSettingValueProvider.ProviderName, fallback: false)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Get_Null_For_An_Unknown_Provider()
    {
        _settingStore.Set(TestSettingNames.TestSettingWithoutDefaultValue, GlobalSettingValueProvider.ProviderName, "global-value");

        (await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingWithoutDefaultValue, "Unknown")).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Decrypt_Encrypted_Values()
    {
        var setting = await GetRequiredService<ISettingDefinitionManager>().GetAsync(TestSettingNames.TestSettingEncrypted);
        _tenantProvider.Values[TestSettingNames.TestSettingEncrypted] = GetRequiredService<ISettingEncryptionService>().Encrypt(setting, "secret");

        var value = await _manager.GetOrNullWithProviderAsync(TestSettingNames.TestSettingEncrypted, TestTenantSettingValueProvider.ProviderName, fallback: false);

        value.ShouldNotBeNull();
        value.Value.ShouldBe("secret");
    }

    private class TestTenantSettingValueProvider : ISettingValueProvider
    {
        public const string ProviderName = "TestTenant";

        public Dictionary<string, string> Values { get; } = new();

        public string Name => ProviderName;

        public Task<string> GetOrNullAsync(SettingDefinition setting)
        {
            return Task.FromResult(Values.GetOrDefault(setting.Name));
        }

        public Task<List<SettingValue>> GetAllAsync(SettingDefinition[] settings)
        {
            return Task.FromResult(settings.Select(x => new SettingValue(x.Name, Values.GetOrDefault(x.Name))).ToList());
        }
    }

    private class InMemorySettingStore : ISettingStore
    {
        private readonly Dictionary<(string, string, string), string> _values = new();

        public void Set(string name, string providerName, string value, string providerKey = null)
        {
            _values[(name, providerName, providerKey)] = value;
        }

        public Task<string> GetOrNullAsync(string name, string providerName, string providerKey)
        {
            return Task.FromResult<string>(_values.GetOrDefault((name, providerName, providerKey)));
        }

        public Task<List<SettingValue>> GetAllAsync(string[] names, string providerName, string providerKey)
        {
            return Task.FromResult(names.Select(x => new SettingValue(x, _values.GetOrDefault((x, providerName, providerKey)))).ToList());
        }
    }
}
