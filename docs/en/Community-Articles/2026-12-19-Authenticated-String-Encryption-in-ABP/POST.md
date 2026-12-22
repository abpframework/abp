# From 11 Characters to 98: Authenticated String Encryption in ABP

> This feature is available since ABP 11.2.

Open the settings page of an ABP application, enter `Volobox.io!` as the SMTP password and save it. With the new encryption format in ABP 11.2, something like this ends up in the database:

```text
ABPv2:AgABhqDS/GRIzn4qOdIIbgI+SMvb1I2UgCRCaUH0EAWBr/PbZnO46u7/7GZeTBuchXP9UqN100eUzAGC4+WVBFTbnP86
```

The password has 11 characters, and the saved value has 98. This article explains where those 98 characters come from. We will encrypt this password step by step and look at the real bytes after each step. You don't need to know anything about cryptography to follow along.

## The String Encryption Service

ABP's `IStringEncryptionService` is for texts that you want to store encrypted and read back later. It has two methods, `Encrypt` and `Decrypt`, and it is already installed in the startup templates. You inject it and use it:

```csharp
public class PaymentManager : DomainService
{
    private readonly IStringEncryptionService _stringEncryptionService;

    public PaymentManager(IStringEncryptionService stringEncryptionService)
    {
        _stringEncryptionService = stringEncryptionService;
    }

    public string? Protect(string apiKey)
    {
        return _stringEncryptionService.Encrypt(apiKey);
    }

    public string? Read(string encryptedApiKey)
    {
        return _stringEncryptionService.Decrypt(encryptedApiKey);
    }
}
```

We use it a lot in [Volobox](https://volobox.io), our workspace for people and AI agents. When you connect your GitHub, GitLab or Google account there, the tokens go through this service before they are saved.

You may be using it already without calling it. If a setting is defined with `isEncrypted: true`, ABP encrypts the value when it is saved and decrypts it when it is read. The SMTP password is one of these settings, and you can define your own in the same way:

```csharp
context.Add(
    new SettingDefinition("MyApp.PaymentApiKey", isEncrypted: true)
);
```

![Who uses the string encryption service](images/service.png)

The encryption keys come from a pass phrase and a salt in your configuration. You can also pass a different pass phrase or salt to each call.

The login passwords of your users are handled differently. They never need to be read back, so the Identity module hashes them instead. I wrote about the difference, and about the other places where ABP uses encryption, in [Encryption and Decryption in ABP Framework](https://abp.io/community/articles/encryption-and-decryption-in-abp-framework-37uqhdwz).

## What V2 Adds

The format ABP has used until now is called **V1**. It is still supported and remains the default for new values. ABP 11.2 adds **V2**, which brings two things:

- Each value is encrypted with its own random starting point, so saving the same text twice gives two different results.
- Each value carries an authentication tag. It works like the seal on an envelope: ABP checks it first, and decrypts the value only if nothing was changed.

To use it, add `Format` to the `StringEncryption` section of your `appsettings.json`:

```json
"StringEncryption": {
  "Format": "V2"
}
```

Or set it in the `ConfigureServices` method of your module:

```csharp
Configure<AbpStringEncryptionOptions>(options =>
{
    options.Format = StringEncryptionFormat.V2;
});
```

That is enough for a new application that has its own pass phrase in the configuration, and your code stays the same. If you already have encrypted values, see [Moving Existing Values to V2](#moving-existing-values-to-v2) before you change the option.

Now let's see what happens to our password. These are the five steps:

![The five steps of V2 encryption](images/journey.png)

The values in this article were created with ABP's built-in pass phrase and salt, so you can decrypt them in your own test application and check that they are real. The bytes in the images are written in hexadecimal.

## Step 1: Derive the Keys

AES is the algorithm that does the actual encryption. V2 uses AES-256, which needs a 32-byte key. A pass phrase is usually shorter and much easier to guess than 32 random bytes, so ABP doesn't use it directly. It runs the pass phrase through PBKDF2, together with the salt, which is an extra input from your configuration:

![Deriving two keys from a pass phrase](images/two-keys.png)

PBKDF2 repeats the same calculation 100,000 times by default. If you did one round per second by hand, it would take you more than a day. My machine needs about 15 ms, but somebody who tries millions of pass phrases has to pay that price for each one.

The result is a master key. ABP derives two separate keys from it, one for AES and one for the authentication tag.

ABP doesn't repeat this work for every value. It keeps the derived keys in memory and uses them again for the same pass phrase, salt and iteration count. The first call took about 20 ms on my machine. With the keys in memory, encrypting an 11-character password like ours takes about 2.5 μs.

## Step 2: Generate a Random IV

AES also needs a starting point, called the initialization vector (IV). V2 generates 16 random bytes for each value. I saved our password three times, and this is what I got:

![The same password saved three times](images/random-iv.png)

All three values decrypt to `Volobox.io!`, but if you only look at the encrypted values, you can't tell that they are the same password.

The gray part at the beginning is the same because all three use the same format version and iteration count. We will see these two again in step 5.

## Step 3: Encrypt with AES

AES works on blocks of 16 bytes. Our password takes 11 bytes in UTF-8, so 5 bytes are missing, and ABP fills them with the number 5. This is called PKCS#7 padding. When the value is decrypted, the last byte tells how many bytes to remove.

![Encrypting one block](images/blocks.png)

The block is first combined with the random IV using XOR, which compares the two bit by bit and writes 1 where they are different. The result is then encrypted with AES. Look at the letter `o`, which appears four times in `Volobox.io!`. After the XOR, those four letters have become `93`, `27`, `11` and `67`, so even the repetition is gone before AES starts its work.

Longer texts need more blocks. From the second one on, each block is combined with the encrypted block before it, so the random IV affects all of them. This is called cipher block chaining, the CBC in AES-CBC:

![Each block is combined with the encrypted block before it](images/chain.png)

## Step 4: Add the Authentication Tag

Next, ABP calculates a 32-byte tag with HMAC-SHA256, a hash that needs a key. It uses the second key from step 1. The tag covers the version, the iteration count, the IV and the encrypted text, and you need the key to calculate a valid one for a different value.

The tag reacts to even the smallest change. To show this, I flipped a single bit in the encrypted text, which changed one byte from `24` to `25`, and calculated the tag again:

![One changed bit gives a completely different tag](images/tag.png)

In this example, a one-bit change in the encrypted text changed 136 of the 256 bits in the tag.

## Step 5: Put It All Together

Finally, ABP joins all the parts and converts them to Base64, which turns binary data into plain characters. Then it adds the `ABPv2:` prefix:

![All the bytes of the V2 value](images/v2-value.png)

That is 1 + 4 + 16 + 16 + 32 = 69 bytes. Base64 turns them into 92 characters, and the prefix adds 6 more. These are the 98 characters from the beginning of the article.

Two of these parts are useful later:

- **The prefix** tells ABP which format a value uses. Base64 never contains a `:`, so a V1 value can't be confused with V2.
- **The iteration count** is saved with the value. The bytes `00 01 86 a0` are the number 100,000. You can increase `KdfIterations` in the future (up to 600,000), and ABP still knows how to read the older values.

The pass phrase and the salt are not part of the value. ABP takes them from your configuration.

## Reading the Value Back

When the application sends an email, ABP reads the setting and passes the value to `IStringEncryptionService`. The service calculates the tag again and compares it with the saved one:

![Decrypting a V2 value](images/decrypt.png)

If the tags match, the value is decrypted and you get `Volobox.io!` back. If they don't, the service throws an exception and doesn't try to decrypt it:

```text
System.Security.Cryptography.CryptographicException: The encrypted text could not be
verified! It was modified or a wrong pass phrase/salt was used.
```

You can also see this message if one of your services is configured with a different pass phrase or salt. For encrypted settings, like our SMTP password, the setting system catches the exception, writes it to the log and returns the stored value by default. You can change this, as we will see [below](#moving-existing-values-to-v2).

If you have used [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/introduction), these steps may look familiar, because its default is also AES-256-CBC with HMAC-SHA256. Data Protection creates and rotates its own keys, while `IStringEncryptionService` derives the keys from your pass phrase and salt.

## V1 and V2 Compared

| | V1 | V2 |
| --- | --- | --- |
| Encryption | AES-CBC, 256-bit by default | AES-256-CBC |
| IV | From your configuration | Random for each value |
| Authentication tag | - | HMAC-SHA256 |
| Key derivation | PBKDF2-SHA1, 1,000 rounds on each call | PBKDF2-SHA256, 100,000 rounds by default, keys kept in memory |
| Encrypting 11 characters | about 1 ms | about 2.5 μs with the keys in memory |
| .NET Standard 2.0 | Yes | No |

I measured the times with BenchmarkDotNet on .NET 11 and an Apple M4 Pro, so expect different numbers on your server.

## Moving Existing Values to V2

ABP reads both formats, so V1 and V2 values can stay in the same table while you move:

![Four steps from V1 to V2](images/switch.png)

1. **Upgrade** all the applications that read or write the values. ABP versions before 11.2 can't read V2.
2. **Switch** `Format` to `V2` in all of them. Don't change the pass phrase, salt, IV or key size, because the V1 values still need them.
3. **Re-encrypt** the existing values. For the SMTP password, enter it again in the settings page and save. If you have encrypted settings in `appsettings.json`, replace them with new ones. The credentials that the AWS, Aliyun and Bunny BLOB providers keep in the cache are saved as V2 the next time they are cached.
4. **Finish** by accepting only V2, when there are no V1 values left.

You can take your time with step 4, since everything already works without it. It makes sure that every value ABP decrypts has a tag:

```csharp
Configure<AbpStringEncryptionOptions>(options =>
{
    options.Format = StringEncryptionFormat.V2;
    options.AllowV1Decryption = false;
});

Configure<AbpSettingOptions>(options =>
{
    options.ReturnOriginalValueIfDecryptFailed = false;
});
```

The second option is for encrypted settings. When a setting can't be decrypted, ABP returns the stored value by default, which is useful if you turn on encryption for a setting that already has a value. With `false`, it returns an empty string.

> If you have an encrypted setting stored as plain text, like `Abp.Mailing.Smtp.Password` in `appsettings.json`, encrypt it before you set this option to `false`.

## Things to Keep in Mind

- **Use your own pass phrase.** The built-in one is public, and that is why you can decrypt the values in this article. Yours is under `StringEncryption:DefaultPassPhrase` in the configuration. Keep it as long as you have values encrypted with it.
- **V2 values are longer**, by 74 or 78 characters. With the default column length of 2048 characters, an encrypted setting can have up to 1471 bytes of text (1535 bytes in V1), so check your long settings before you re-encrypt them.
- **The tag covers the value only.** The name of the setting is not part of it.
- **V2 is not available for .NET Framework applications**, because .NET Standard 2.0 doesn't have the required APIs. They can continue to use V1.

## Summary

V2 gives every encrypted value its own random IV and an authentication tag, and you enable it with a single option. New applications can start with it, and existing ones can move whenever they are ready, since ABP reads both formats by default.

## References

- [String Encryption](https://abp.io/docs/latest/framework/infrastructure/string-encryption)
- [Settings](https://abp.io/docs/latest/framework/infrastructure/settings)
- [Encryption and Decryption in ABP Framework](https://abp.io/community/articles/encryption-and-decryption-in-abp-framework-37uqhdwz) (its string encryption part describes V1)
- [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/introduction)
