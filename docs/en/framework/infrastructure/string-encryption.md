```json
//[doc-seo]
{
    "Description": "Learn how to securely encrypt and decrypt strings in your ABP applications with easy installation and usage guides."
}
```

# String Encryption

ABP provides string encryption feature that allows to **Encrypt** and **Decrypt** strings.

##  Installation

> This package is already installed by default with the startup template. So, most of the time, you don't need to install it manually.

If installation is needed, it is suggested to use the [ABP CLI](../../cli) to install this package.

### Using the ABP CLI

Open a command line window in the folder of the project (.csproj file) and type the following command:

```bash
abp add-package Volo.Abp.Security
```

### Manual Installation

If you want to manually install;

1. Add the [Volo.Abp.Security](https://www.nuget.org/packages/Volo.Abp.Security) NuGet package to your project:

   `dotnet add package Volo.Abp.Security`

2. Add the `AbpSecurityModule` to the dependency list of your module:

   ```csharp
   [DependsOn(
       //...other dependencies
       typeof(AbpSecurityModule) // <-- Add module dependency like that
       )]
   public class YourModule : AbpModule
   {
   }
   ```

## Using String Encryption

All encryption operations are included in `IStringEncryptionService`. You can inject it and start to use.

```csharp
 public class MyService : DomainService
 {
     protected IStringEncryptionService StringEncryptionService { get; }

     public MyService(IStringEncryptionService stringEncryptionService)
     {
         StringEncryptionService = stringEncryptionService;
     }

     public string Encrypt(string value)
     {
         // To encrypt a value
         return StringEncryptionService.Encrypt(value);
     }

     public string Decrypt(string value)
     {
         // To decrypt a value
         return StringEncryptionService.Decrypt(value);
     }
 }
```

### Using Custom PassPhrase

`IStringEncryptionService` methods has **passPhrase** parameter with default value and it uses default PassPhrase when you don't pass passPhrase parameter.

```csharp
// Default Pass Phrase
var encryptedValue = StringEncryptionService.Encrypt(value);

// Custom Pass Phrase
var encryptedValue = StringEncryptionService.Encrypt(value, "MyCustomPassPhrase");

// Encrypt & Decrypt have same parameters.
var decryptedValue = StringEncryptionService.Decrypt(encryptedValue, "MyCustomPassPhrase");
```

### Using Custom Salt

`IStringEncryptionService` methods has **salt** parameter with default value and it uses default Salt when you don't pass the parameter.

```csharp
// Default Salt
var encryptedValue = StringEncryptionService.Encrypt(value);

// Custom Salt
var encryptedValue = StringEncryptionService.Encrypt(value, salt: Encoding.UTF8.GetBytes("MyCustomSalt")); 

// Encrypt & Decrypt have same parameters.
var decryptedValue = StringEncryptionService.Decrypt(encryptedValue, salt: Encoding.UTF8.GetBytes("MyCustomSalt"));
```

***

## String Encryption Options

Default values can be configured with `AbpStringEncryptionOptions` type.

```csharp
Configure<AbpStringEncryptionOptions>(opts =>
{
    opts.DefaultPassPhrase = "MyStrongPassPhrase";
    opts.DefaultSalt = Encoding.UTF8.GetBytes("MyStrongSalt");
    opts.Format = StringEncryptionFormat.V2;
    opts.KdfIterations = 100_000;
});
```

- **DefaultPassPhrase**: Default password to encrypt/decrypt texts. It's recommended to set to another value for security. Default value: `gsKnGZ041HLL4IM8`

- **Format**: The format used to encrypt new values. See the [Encryption Formats](#encryption-formats) section. Default value: `StringEncryptionFormat.V1`

- **KdfIterations**: The PBKDF2-HMAC-SHA256 iteration count used to derive the keys of the `V2` format. It must be between `100,000` and `600,000`. Changing it only affects the new values. Default value: `100,000`

- **AllowV1Decryption**: Whether values in the `V1` format can still be decrypted when `Format` is `V2`. It has no effect when `Format` is `V1`. See the [Encryption Formats](#encryption-formats) section. Default value: `true`

- **DefaultSalt**: A value which is used as salt while  encrypting/decrypting.

  Default value: `Encoding.ASCII.GetBytes("hgt!16kl")`

- **InitVectorBytes:** The initialization vector used by AES. It must be exactly 16 bytes, regardless of the configured key size.

  Default value: `Encoding.ASCII.GetBytes("jkE49230Tf093b42")`

- **Keysize:** The AES key size in bits. Use a key size supported by AES: `128`, `192`, or `256`.

  Default value: `256`

> `InitVectorBytes` and `Keysize` are only used by the `V1` format. The `V2` format always uses AES-256 with a random initialization vector for each value.

All options can also be set in the `StringEncryption` section of the configuration (e.g. `appsettings.json`):

```json
"StringEncryption": {
  "DefaultPassPhrase": "MyStrongPassPhrase",
  "DefaultSalt": "MyStrongSalt",
  "Format": "V2",
  "KdfIterations": 100000
}
```

## Encryption Formats

`IStringEncryptionService` supports two formats. The `Decrypt` method detects the format of the given text, so values encrypted in either format can be decrypted by default. The `Format` option determines how **new** values are encrypted.

- **V1** (default): The original format. AES-CBC with a fixed initialization vector and a key derived by PBKDF2-HMAC-SHA1 with 1,000 iterations. The same plain text always produces the same encrypted text and the encrypted text isn't integrity protected. It is kept as the default for backward compatibility.
- **V2**: AES-256-CBC with a random initialization vector for each value, authenticated with HMAC-SHA256 (encrypt-then-MAC), using keys derived by PBKDF2-HMAC-SHA256 with `KdfIterations` iterations. Encrypting the same plain text twice produces different encrypted texts, and a modified encrypted text (or a wrong pass phrase/salt) is rejected with a `CryptographicException`. Encrypted texts start with the `ABPv2:` prefix and are around 80 characters longer than the `V1` ones. This format isn't available on .NET Standard 2.0 targets (like .NET Framework): encrypting or decrypting a `V2` value throws a `PlatformNotSupportedException`.

It is recommended to use the `V2` format. New applications can directly set the `Format` option to `V2`.

### Switching to the V2 Format

Earlier ABP versions can't decrypt the `V2` values, and the existing values are not re-encrypted automatically. Follow the steps below if you already have encrypted values:

1. Upgrade **all applications that decrypt the same values**, without changing the `Format` option. For example, in a microservice solution, the [encrypted settings](settings.md) are stored in a shared database and read by all services.
2. Set the `Format` option to `V2` in all these applications. Keep the `DefaultPassPhrase`, `DefaultSalt`, `InitVectorBytes` and `Keysize` options unchanged, otherwise the existing values can't be decrypted.
3. Save the existing values again to convert them to the `V2` format, including the [encrypted settings in the `appsettings.json` file](settings.md#encrypting-setting-values-in-the-application-configuration). The credentials cached by the AWS, Aliyun and Bunny BLOB providers are converted once the cache entries expire.
4. Set the `AllowV1Decryption` option to `false`. Until then, someone who can write to the database can replace a `V2` value with a `V1` value, which has no integrity check.

For the encrypted settings, also set `AbpSettingOptions.ReturnOriginalValueIfDecryptFailed` to `false` in the last step. Otherwise, the [setting system](settings.md#isettingencryptionservice) returns the original value if it can't be decrypted, so a modified or unencrypted value is still used. Before doing that, make sure that no encrypted setting is stored as plain text (e.g. `Abp.Mailing.Smtp.Password` in the `appsettings.json` file).

> An encrypted setting value can have at most 2048 characters by default, which is 1471 bytes of plain text in the `V2` format (1535 bytes in `V1`).
