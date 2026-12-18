using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.Security.Encryption;

public class StringEncryptionService_Tests : AbpIntegratedTest<AbpSecurityTestModule>
{
    private readonly IStringEncryptionService _stringEncryptionService;

    public StringEncryptionService_Tests()
    {
        _stringEncryptionService = GetRequiredService<IStringEncryptionService>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("This is a plain text!")]
    public void Should_Enrypt_And_Decrpyt_With_Default_Options(string plainText)
    {
        _stringEncryptionService
            .Decrypt(_stringEncryptionService.Encrypt(plainText))
            .ShouldBe(plainText);
    }

    [Fact]
    public void Should_Use_V1_Format_By_Default()
    {
        GetRequiredService<IOptions<AbpStringEncryptionOptions>>().Value.Format.ShouldBe(StringEncryptionFormat.V1);

        var encrypted = _stringEncryptionService.Encrypt("This is a plain text!");
        encrypted.ShouldNotStartWith(StringEncryptionService.V2Prefix);
        encrypted.ShouldBe(_stringEncryptionService.Encrypt("This is a plain text!"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("This is a plain text!")]
    [InlineData("Unicode: çğıöşü ÇĞİÖŞÜ 日本語 🔐")]
    [InlineData("A text that is exactly 32 chars!")]
    public void Should_Encrypt_And_Decrypt_With_V2_Format(string? plainText)
    {
        var service = CreateService(StringEncryptionFormat.V2);

        var encrypted = service.Encrypt(plainText);
        if (plainText != null)
        {
            encrypted.ShouldStartWith(StringEncryptionService.V2Prefix);
        }

        service.Decrypt(encrypted).ShouldBe(plainText);
    }

    [Fact]
    public void V2_Should_Produce_Different_Encrypted_Texts_For_The_Same_Plain_Text()
    {
        var service = CreateService(StringEncryptionFormat.V2);

        var encrypted1 = service.Encrypt("This is a plain text!");
        var encrypted2 = service.Encrypt("This is a plain text!");

        encrypted1.ShouldNotBe(encrypted2);
        service.Decrypt(encrypted1).ShouldBe("This is a plain text!");
        service.Decrypt(encrypted2).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V2_Should_Support_Custom_PassPhrase_And_Salt()
    {
        var service = CreateService(StringEncryptionFormat.V2);
        var salt = Encoding.UTF8.GetBytes("MyCustomSalt");

        var encrypted = service.Encrypt("This is a plain text!", "MyCustomPassPhrase", salt);

        service.Decrypt(encrypted, "MyCustomPassPhrase", salt).ShouldBe("This is a plain text!");
        Assert.Throws<CryptographicException>(() => service.Decrypt(encrypted, "AnotherPassPhrase", salt));
        Assert.Throws<CryptographicException>(() => service.Decrypt(encrypted, "MyCustomPassPhrase", Encoding.UTF8.GetBytes("AnotherSalt")));
        Assert.Throws<CryptographicException>(() => service.Decrypt(encrypted));
    }

    [Fact]
    public void V2_Should_Decrypt_Values_Encrypted_In_V1_Format()
    {
        var encrypted = CreateService(StringEncryptionFormat.V1).Encrypt("This is a plain text!");

        CreateService(StringEncryptionFormat.V2).Decrypt(encrypted).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V1_Should_Decrypt_Values_Encrypted_In_V2_Format()
    {
        var encrypted = CreateService(StringEncryptionFormat.V2).Encrypt("This is a plain text!");

        CreateService(StringEncryptionFormat.V1).Decrypt(encrypted).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V2_Should_Decrypt_Values_Encrypted_With_Another_Iteration_Count()
    {
        var encrypted = CreateService(StringEncryptionFormat.V2, kdfIterations: 150_000).Encrypt("This is a plain text!");

        CreateService(StringEncryptionFormat.V2, kdfIterations: 100_000).Decrypt(encrypted).ShouldBe("This is a plain text!");
    }

    [Theory]
    [InlineData(0)] // version
    [InlineData(4)] // kdf iterations
    [InlineData(9)] // iv
    [InlineData(29)] // ciphertext
    [InlineData(-1)] // tag
    public void V2_Should_Throw_When_The_Encrypted_Text_Is_Modified(int byteIndex)
    {
        var service = CreateService(StringEncryptionFormat.V2);
        var payload = Convert.FromBase64String(service.Encrypt("This is a plain text!")!.Substring(StringEncryptionService.V2Prefix.Length));

        payload[byteIndex < 0 ? payload.Length + byteIndex : byteIndex] ^= 0x01;

        Assert.Throws<CryptographicException>(() => service.Decrypt(StringEncryptionService.V2Prefix + Convert.ToBase64String(payload)));
    }

    [Fact]
    public void V2_Should_Throw_When_The_Encrypted_Text_Is_Truncated()
    {
        var service = CreateService(StringEncryptionFormat.V2);
        var payload = Convert.FromBase64String(service.Encrypt("This is a plain text!")!.Substring(StringEncryptionService.V2Prefix.Length));

        Assert.Throws<CryptographicException>(() => service.Decrypt(StringEncryptionService.V2Prefix + Convert.ToBase64String(payload, 0, 40)));
    }

    [Theory]
    [InlineData(99_999)]
    [InlineData(600_001)]
    public void V2_Should_Throw_For_Invalid_Iteration_Count(int kdfIterations)
    {
        Assert.Throws<AbpException>(() => CreateService(StringEncryptionFormat.V2, kdfIterations).Encrypt("This is a plain text!"));
    }

    private static StringEncryptionService CreateService(StringEncryptionFormat format, int kdfIterations = 100_000)
    {
        return new StringEncryptionService(Microsoft.Extensions.Options.Options.Create(new AbpStringEncryptionOptions
        {
            Format = format,
            KdfIterations = kdfIterations
        }));
    }
}
