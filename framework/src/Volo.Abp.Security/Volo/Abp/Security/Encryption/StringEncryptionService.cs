using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.Security.Encryption;

/// <summary>
/// Can be used to simply encrypt/decrypt texts.
/// </summary>
public class StringEncryptionService : IStringEncryptionService, ITransientDependency
{
    /// <summary>
    /// Prefix of the texts encrypted in the <see cref="StringEncryptionFormat.V2"/> format.
    /// It contains a ':' character which never appears in a Base64 string,
    /// so it can not collide with a text encrypted in the <see cref="StringEncryptionFormat.V1"/> format.
    /// </summary>
    public const string V2Prefix = "ABPv2:";

    public const int V2MinKdfIterations = 100_000;
    public const int V2MaxKdfIterations = 600_000;

    // V2 payload (Base64 encoded after the prefix):
    // version(1) + kdfIterations(4, big-endian) + iv(16) + ciphertext(n * 16) + HMAC-SHA256 tag(32).
    // The tag covers everything before it.
    private const byte V2Version = 2;
    private const int V2IvSize = 16;
    private const int V2HeaderSize = 1 + 4 + V2IvSize;
    private const int V2TagSize = 32;
    private const int AesBlockSize = 16;

    private const int MaxV2KeyCacheSize = 1024;
    private static readonly ConcurrentDictionary<string, V2Keys> V2KeyCache = new();
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    protected AbpStringEncryptionOptions Options { get; }

    public StringEncryptionService(IOptions<AbpStringEncryptionOptions> options)
    {
        Options = options.Value;
    }

    public virtual string? Encrypt(string? plainText, string? passPhrase = null, byte[]? salt = null)
    {
        if (plainText == null)
        {
            return null;
        }

        passPhrase ??= Options.DefaultPassPhrase;
        salt ??= Options.DefaultSalt;

        return Options.Format == StringEncryptionFormat.V2
            ? EncryptV2(plainText, passPhrase, salt)
            : EncryptV1(plainText, passPhrase, salt);
    }

    public virtual string? Decrypt(string? cipherText, string? passPhrase = null, byte[]? salt = null)
    {
        if (string.IsNullOrEmpty(cipherText))
        {
            return null;
        }

        passPhrase ??= Options.DefaultPassPhrase;
        salt ??= Options.DefaultSalt;

        return cipherText!.StartsWith(V2Prefix, StringComparison.Ordinal)
            ? DecryptV2(cipherText, passPhrase, salt)
            : DecryptV1(cipherText, passPhrase, salt);
    }

    protected virtual string EncryptV1(string plainText, string passPhrase, byte[] salt)
    {
        var plainTextBytes = Encoding.UTF8.GetBytes(plainText);
        using var password = new Rfc2898DeriveBytes(passPhrase, salt);
        var keyBytes = password.GetBytes(Options.Keysize / 8);
        using var symmetricKey = Aes.Create();
        symmetricKey.Mode = CipherMode.CBC;
        using var encryptor = symmetricKey.CreateEncryptor(keyBytes, Options.InitVectorBytes);
        using var memoryStream = new MemoryStream();
        using var cryptoStream = new CryptoStream(memoryStream, encryptor, CryptoStreamMode.Write);
        cryptoStream.Write(plainTextBytes, 0, plainTextBytes.Length);
        cryptoStream.FlushFinalBlock();
        var cipherTextBytes = memoryStream.ToArray();
        return Convert.ToBase64String(cipherTextBytes);
    }

    protected virtual string DecryptV1(string cipherText, string passPhrase, byte[] salt)
    {
        var cipherTextBytes = Convert.FromBase64String(cipherText);
        using var password = new Rfc2898DeriveBytes(passPhrase, salt);
        var keyBytes = password.GetBytes(Options.Keysize / 8);
        using var symmetricKey = Aes.Create();
        symmetricKey.Mode = CipherMode.CBC;
        using var decryptor = symmetricKey.CreateDecryptor(keyBytes, Options.InitVectorBytes);
        using var memoryStream = new MemoryStream(cipherTextBytes);
        using var cryptoStream = new CryptoStream(memoryStream, decryptor, CryptoStreamMode.Read);
        var plainTextBytes = new byte[cipherTextBytes.Length];
        var totalReadCount = 0;
        while (totalReadCount < cipherTextBytes.Length)
        {
            var buffer = new byte[cipherTextBytes.Length];
            var readCount = cryptoStream.Read(buffer, 0, buffer.Length);
            if (readCount == 0)
            {
                break;
            }

            for (var i = 0; i < readCount; i++)
            {
                plainTextBytes[i + totalReadCount] = buffer[i];
            }

            totalReadCount += readCount;
        }

        return Encoding.UTF8.GetString(plainTextBytes, 0, totalReadCount);
    }

    protected virtual string EncryptV2(string plainText, string passPhrase, byte[] salt)
    {
#if NETSTANDARD2_0
        throw new PlatformNotSupportedException($"The {nameof(StringEncryptionFormat.V2)} string encryption format is not supported on .NET Standard 2.0!");
#else
        var kdfIterations = Options.KdfIterations;
        if (kdfIterations < V2MinKdfIterations || kdfIterations > V2MaxKdfIterations)
        {
            throw new AbpException(
                $"{nameof(AbpStringEncryptionOptions)}.{nameof(AbpStringEncryptionOptions.KdfIterations)} " +
                $"must be between {V2MinKdfIterations} and {V2MaxKdfIterations}!");
        }

        var keys = GetV2Keys(passPhrase, salt, kdfIterations);

        var iv = new byte[V2IvSize];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(iv);
        }

        var plainTextBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherTextBytes;
        using (var aes = Aes.Create())
        {
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var encryptor = aes.CreateEncryptor(keys.EncryptionKey, iv);
            cipherTextBytes = encryptor.TransformFinalBlock(plainTextBytes, 0, plainTextBytes.Length);
        }

        var payload = new byte[V2HeaderSize + cipherTextBytes.Length + V2TagSize];
        payload[0] = V2Version;
        WriteInt32BigEndian(payload, 1, kdfIterations);
        Buffer.BlockCopy(iv, 0, payload, 5, V2IvSize);
        Buffer.BlockCopy(cipherTextBytes, 0, payload, V2HeaderSize, cipherTextBytes.Length);

        var authenticatedLength = V2HeaderSize + cipherTextBytes.Length;
        using (var hmac = new HMACSHA256(keys.AuthenticationKey))
        {
            var tag = hmac.ComputeHash(payload, 0, authenticatedLength);
            Buffer.BlockCopy(tag, 0, payload, authenticatedLength, V2TagSize);
        }

        return V2Prefix + Convert.ToBase64String(payload);
#endif
    }

    protected virtual string DecryptV2(string cipherText, string passPhrase, byte[] salt)
    {
#if NETSTANDARD2_0
        throw new PlatformNotSupportedException($"The {nameof(StringEncryptionFormat.V2)} string encryption format is not supported on .NET Standard 2.0!");
#else
        var payload = Convert.FromBase64String(cipherText.Substring(V2Prefix.Length));

        var cipherTextLength = payload.Length - V2HeaderSize - V2TagSize;
        if (cipherTextLength < AesBlockSize || cipherTextLength % AesBlockSize != 0 || payload[0] != V2Version)
        {
            throw new CryptographicException("The encrypted text is not in a valid format!");
        }

        // The iteration count is read before the tag can be verified, so it is bounded
        // to prevent a tampered value from forcing an arbitrarily expensive key derivation.
        var kdfIterations = ReadInt32BigEndian(payload, 1);
        if (kdfIterations < V2MinKdfIterations || kdfIterations > V2MaxKdfIterations)
        {
            throw new CryptographicException("The encrypted text is not in a valid format!");
        }

        var keys = GetV2Keys(passPhrase, salt, kdfIterations);

        var authenticatedLength = V2HeaderSize + cipherTextLength;
        using (var hmac = new HMACSHA256(keys.AuthenticationKey))
        {
            var expectedTag = hmac.ComputeHash(payload, 0, authenticatedLength);
            if (!CryptographicOperations.FixedTimeEquals(expectedTag, new ReadOnlySpan<byte>(payload, authenticatedLength, V2TagSize)))
            {
                throw new CryptographicException("The encrypted text could not be verified! It was modified or a wrong pass phrase/salt was used.");
            }
        }

        var iv = new byte[V2IvSize];
        Buffer.BlockCopy(payload, 5, iv, 0, V2IvSize);

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        using var decryptor = aes.CreateDecryptor(keys.EncryptionKey, iv);
        var plainTextBytes = decryptor.TransformFinalBlock(payload, V2HeaderSize, cipherTextLength);
        return Encoding.UTF8.GetString(plainTextBytes);
#endif
    }

#if !NETSTANDARD2_0
    private static V2Keys GetV2Keys(string passPhrase, byte[] salt, int kdfIterations)
    {
        var passPhraseBytes = GetPassPhraseBytes(passPhrase);
        try
        {
            // The cache key doesn't hold the pass phrase itself
            string cacheKey;
            using (var sha256 = SHA256.Create())
            {
                cacheKey = kdfIterations + ":" + Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(sha256.ComputeHash(passPhraseBytes));
            }

            if (V2KeyCache.TryGetValue(cacheKey, out var keys))
            {
                return keys;
            }

            keys = DeriveV2Keys(passPhraseBytes, salt, kdfIterations);

            if (V2KeyCache.Count >= MaxV2KeyCacheSize)
            {
                V2KeyCache.Clear();
            }

            V2KeyCache[cacheKey] = keys;
            return keys;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passPhraseBytes);
        }
    }

    private static V2Keys DeriveV2Keys(byte[] passPhraseBytes, byte[] salt, int kdfIterations)
    {
#if NET8_0_OR_GREATER
        var masterKey = Rfc2898DeriveBytes.Pbkdf2(passPhraseBytes, salt, kdfIterations, HashAlgorithmName.SHA256, 32);
#else
        byte[] masterKey;
        using (var pbkdf2 = new Rfc2898DeriveBytes(passPhraseBytes, salt, kdfIterations, HashAlgorithmName.SHA256))
        {
            masterKey = pbkdf2.GetBytes(32);
        }
#endif
        try
        {
            // Separate keys for encryption and authentication, expanded from the master key
            // (equivalent to HKDF-Expand with a single output block).
            using var hmac = new HMACSHA256(masterKey);
            return new V2Keys(
                hmac.ComputeHash(GetKeyInfo("Volo.Abp.StringEncryption.V2.Encryption")),
                hmac.ComputeHash(GetKeyInfo("Volo.Abp.StringEncryption.V2.Authentication"))
            );
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
        }
    }

    private static byte[] GetKeyInfo(string label)
    {
        var labelBytes = Encoding.ASCII.GetBytes(label);
        var info = new byte[labelBytes.Length + 1];
        Buffer.BlockCopy(labelBytes, 0, info, 0, labelBytes.Length);
        info[labelBytes.Length] = 1;
        return info;
    }

    private static byte[] GetPassPhraseBytes(string passPhrase)
    {
        try
        {
            return StrictUtf8.GetBytes(passPhrase);
        }
        catch (EncoderFallbackException ex)
        {
            throw new AbpException("The string encryption pass phrase contains invalid characters (unpaired surrogates)!", ex);
        }
    }

    private static void WriteInt32BigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static int ReadInt32BigEndian(byte[] buffer, int offset)
    {
        return (buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];
    }
#endif

    private sealed class V2Keys
    {
        public byte[] EncryptionKey { get; }

        public byte[] AuthenticationKey { get; }

        public V2Keys(byte[] encryptionKey, byte[] authenticationKey)
        {
            EncryptionKey = encryptionKey;
            AuthenticationKey = authenticationKey;
        }
    }
}
