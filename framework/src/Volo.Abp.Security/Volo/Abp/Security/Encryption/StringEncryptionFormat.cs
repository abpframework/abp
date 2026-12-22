namespace Volo.Abp.Security.Encryption;

/// <summary>
/// The format used by <see cref="IStringEncryptionService"/> to encrypt new values.
/// Decryption detects the format of the given text. See <see cref="AbpStringEncryptionOptions.AllowV1Decryption"/>.
/// </summary>
public enum StringEncryptionFormat
{
    /// <summary>
    /// The original format: AES-CBC with a fixed IV and a PBKDF2-HMAC-SHA1 (1,000 iterations) derived key,
    /// without an integrity check. Equal plain texts produce equal encrypted texts.
    /// Kept for backward compatibility.
    /// </summary>
    V1 = 1,

    /// <summary>
    /// AES-256-CBC with a random IV per value, authenticated with HMAC-SHA256 (encrypt-then-MAC),
    /// using keys derived by PBKDF2-HMAC-SHA256 (<see cref="AbpStringEncryptionOptions.KdfIterations"/>).
    /// Encrypted texts start with <see cref="StringEncryptionService.V2Prefix"/>.
    /// Not supported on .NET Standard 2.0.
    /// </summary>
    V2 = 2
}
