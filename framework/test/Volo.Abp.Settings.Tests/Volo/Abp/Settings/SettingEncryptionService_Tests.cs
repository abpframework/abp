using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace Volo.Abp.Settings;

public class SettingEncryptionService_Tests
{
    private readonly SettingDefinition _setting = new SettingDefinition("MySetting", isEncrypted: true);

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Should_Decrypt_With_V2_Format(bool allowV1Decryption, bool returnOriginalValueIfDecryptFailed)
    {
        var service = CreateService(StringEncryptionFormat.V2, allowV1Decryption, returnOriginalValueIfDecryptFailed);

        var v2Value = service.Encrypt(_setting, "MyValue");
        var v1Value = CreateService(StringEncryptionFormat.V1).Encrypt(_setting, "MyValue");
        var modifiedV2Value = v2Value.Substring(0, 40) + (v2Value[40] == 'A' ? 'B' : 'A') + v2Value.Substring(41);

        service.Decrypt(_setting, v2Value).ShouldBe("MyValue");
        service.Decrypt(_setting, v1Value).ShouldBe(allowV1Decryption ? "MyValue" : GetFailedValue(v1Value));
        service.Decrypt(_setting, modifiedV2Value).ShouldBe(GetFailedValue(modifiedV2Value));
        service.Decrypt(_setting, "Plain text!").ShouldBe(GetFailedValue("Plain text!"));

        string GetFailedValue(string originalValue) => returnOriginalValueIfDecryptFailed ? originalValue : string.Empty;
    }

    private static SettingEncryptionService CreateService(
        StringEncryptionFormat format,
        bool allowV1Decryption = true,
        bool returnOriginalValueIfDecryptFailed = true)
    {
        return new SettingEncryptionService(
            new StringEncryptionService(Microsoft.Extensions.Options.Options.Create(new AbpStringEncryptionOptions
            {
                Format = format,
                AllowV1Decryption = allowV1Decryption
            })),
            Microsoft.Extensions.Options.Options.Create(new AbpSettingOptions
            {
                ReturnOriginalValueIfDecryptFailed = returnOriginalValueIfDecryptFailed
            }));
    }
}
