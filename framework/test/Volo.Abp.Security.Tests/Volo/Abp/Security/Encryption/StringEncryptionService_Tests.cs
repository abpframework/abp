using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

        var payload = Convert.FromBase64String(encrypted!.Substring(StringEncryptionService.V2Prefix.Length));
        BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(1)).ShouldBe(150_000);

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

    [Theory]
    [InlineData(0)]
    [InlineData(99_999)]
    [InlineData(600_001)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    public void V2_Should_Throw_When_The_Iteration_Count_In_The_Encrypted_Text_Is_Out_Of_Range(int kdfIterations)
    {
        var service = CreateService(StringEncryptionFormat.V2);
        var payload = Convert.FromBase64String(service.Encrypt("This is a plain text!")!.Substring(StringEncryptionService.V2Prefix.Length));

        BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(1), kdfIterations);

        Assert.Throws<CryptographicException>(() => service.Decrypt(StringEncryptionService.V2Prefix + Convert.ToBase64String(payload)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("!!!!")]
    [InlineData("AgABhqA")]
    public void V2_Should_Throw_CryptographicException_When_The_Encrypted_Text_Is_Malformed(string payload)
    {
        var service = CreateService(StringEncryptionFormat.V2);

        Assert.Throws<CryptographicException>(() => service.Decrypt(StringEncryptionService.V2Prefix + payload));
    }

    // The encrypted texts below were generated outside of this code base (PBKDF2, AES and HMAC of Python/OpenSSL).
    // They must never change: a failure here means that the values stored by the existing applications can't be decrypted.
    [Theory]
    [InlineData("/OALB6BNaz2zGwVAoef9bXXQHAU62UNHt5nQ+Q9ksvk=")]
    [InlineData("ABPv2:AgABhqAAAQIDBAUGBwgJCgsMDQ4P10/4lGA6535FiadavVbk5mk7HACuJxF1bXe6cNmdqAB+oVmh8yHss5UCTy5MyQ/2TmDacR6BkTdXxxdaMvD9Mw==")]
    public void Should_Decrypt_Known_Encrypted_Texts(string encrypted)
    {
        CreateService(StringEncryptionFormat.V1).Decrypt(encrypted).ShouldBe("This is a plain text!");
        CreateService(StringEncryptionFormat.V2).Decrypt(encrypted).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V2_Should_Decrypt_Known_V1_Encrypted_Text_With_Custom_Options()
    {
        var service = new StringEncryptionService(Microsoft.Extensions.Options.Options.Create(new AbpStringEncryptionOptions
        {
            Format = StringEncryptionFormat.V2,
            DefaultPassPhrase = "MyCustomPassPhrase",
            DefaultSalt = Encoding.UTF8.GetBytes("MyCustomSalt"),
            InitVectorBytes = Encoding.UTF8.GetBytes("My16ByteInitVect"),
            Keysize = 128
        }));

        service.Decrypt("SGpWJzCg8GcCajmY7OUiAOwjJ1HI8JTbFU4lKRGnjOA=").ShouldBe("This is a plain text!");
        service.Decrypt(service.Encrypt("This is a plain text!")).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V2_Should_Decrypt_Known_Encrypted_Text_With_Another_Iteration_Count()
    {
        // The pass phrase and salt are only used here, so the keys are not in the cache.
        CreateService(StringEncryptionFormat.V2)
            .Decrypt("ABPv2:AgACSfAAAQIDBAUGBwgJCgsMDQ4P2sq+fjNLfjvOTJTXk1b0Nyb2xfFdWjEojXX/oJVzMgu9HbrRZnC8KY98ykiAqor8HLpzf00t+cy4vUCQ5mTe7Q==", "KnownTextPassPhrase", Encoding.UTF8.GetBytes("KnownTextSalt"))
            .ShouldBe("This is a plain text!");
    }

    [Fact]
    public void V2_Should_Reject_A_PassPhrase_With_Invalid_Utf16()
    {
        var service = CreateService(StringEncryptionFormat.V2);

        Assert.Throws<AbpException>(() => service.Encrypt("This is a plain text!", "MyPassPhrase\uD800"));
    }

    [Fact]
    public void V1_Should_Produce_The_Known_Encrypted_Text()
    {
        CreateService(StringEncryptionFormat.V1).Encrypt("This is a plain text!").ShouldBe("/OALB6BNaz2zGwVAoef9bXXQHAU62UNHt5nQ+Q9ksvk=");
    }

    [Fact]
    public void V2_Should_Not_Decrypt_Values_Encrypted_In_V1_Format_If_Not_Allowed()
    {
        var service = CreateService(StringEncryptionFormat.V2, allowV1Decryption: false);

        Assert.Throws<CryptographicException>(() => service.Decrypt(CreateService(StringEncryptionFormat.V1).Encrypt("This is a plain text!")));
        service.Decrypt(CreateService(StringEncryptionFormat.V2).Encrypt("This is a plain text!")).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void AllowV1Decryption_Should_Have_No_Effect_For_V1_Format()
    {
        var service = CreateService(StringEncryptionFormat.V1, allowV1Decryption: false);

        service.Decrypt(service.Encrypt("This is a plain text!")).ShouldBe("This is a plain text!");
        service.Decrypt(CreateService(StringEncryptionFormat.V2).Encrypt("This is a plain text!")).ShouldBe("This is a plain text!");
    }

    [Fact]
    public void Should_Throw_For_Undefined_Format()
    {
        Assert.Throws<AbpException>(() => CreateService((StringEncryptionFormat)3).Encrypt("This is a plain text!"));
    }

    [Fact]
    public void Should_Read_Options_From_Configuration()
    {
        var options = GetOptionsFromConfiguration(new Dictionary<string, string>
        {
            ["StringEncryption:Format"] = "v2",
            ["StringEncryption:KdfIterations"] = "200000",
            ["StringEncryption:AllowV1Decryption"] = "false"
        });

        options.Format.ShouldBe(StringEncryptionFormat.V2);
        options.KdfIterations.ShouldBe(200_000);
        options.AllowV1Decryption.ShouldBeFalse();
    }

    [Fact]
    public void Should_Use_Default_Options_If_Not_Configured()
    {
        var options = GetOptionsFromConfiguration(new Dictionary<string, string>());

        options.Format.ShouldBe(StringEncryptionFormat.V1);
        options.KdfIterations.ShouldBe(100_000);
        options.AllowV1Decryption.ShouldBeTrue();
    }

    [Theory]
    [InlineData("StringEncryption:Format", "V3")]
    [InlineData("StringEncryption:Format", "3")]
    [InlineData("StringEncryption:KdfIterations", "100,000")]
    [InlineData("StringEncryption:AllowV1Decryption", "no")]
    public void Should_Throw_For_Invalid_Configuration(string key, string value)
    {
        var exception = Assert.Throws<AbpException>(() => GetOptionsFromConfiguration(new Dictionary<string, string> { [key] = value }));

        exception.Message.ShouldContain(key);
        exception.Message.ShouldContain(value);
    }

    private static AbpStringEncryptionOptions GetOptionsFromConfiguration(Dictionary<string, string> configuration)
    {
        using var application = AbpApplicationFactory.Create<AbpSecurityModule>(options =>
        {
            options.Services.ReplaceConfiguration(new ConfigurationBuilder().AddInMemoryCollection(configuration).Build());
        });
        using var serviceProvider = application.Services.BuildServiceProvider();

        return serviceProvider.GetRequiredService<IOptions<AbpStringEncryptionOptions>>().Value;
    }

    private static StringEncryptionService CreateService(StringEncryptionFormat format, int kdfIterations = 100_000, bool allowV1Decryption = true)
    {
        return new StringEncryptionService(Microsoft.Extensions.Options.Options.Create(new AbpStringEncryptionOptions
        {
            Format = format,
            KdfIterations = kdfIterations,
            AllowV1Decryption = allowV1Decryption
        }));
    }
}
