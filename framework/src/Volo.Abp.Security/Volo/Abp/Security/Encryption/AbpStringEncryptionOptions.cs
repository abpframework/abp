using System.Text;

namespace Volo.Abp.Security.Encryption;

/// <summary>
/// Options used by <see cref="IStringEncryptionService"/>.
/// </summary>
public class AbpStringEncryptionOptions
{
    /// <summary>
    /// The format used to encrypt new values. Decryption detects the format of the given text,
    /// so values encrypted in either format can be decrypted (see <see cref="AllowV1Decryption"/>).
    /// Switch to <see cref="StringEncryptionFormat.V2"/> only after all applications that decrypt
    /// the values (e.g. all services sharing the same settings database) can read the V2 format.
    /// Default value: <see cref="StringEncryptionFormat.V1"/>.
    /// </summary>
    public StringEncryptionFormat Format { get; set; }

    /// <summary>
    /// PBKDF2-HMAC-SHA256 iteration count used to derive the keys of the <see cref="StringEncryptionFormat.V2"/> format
    /// for newly encrypted values (the count is stored in each encrypted value, so existing values keep working when it changes).
    /// Derived keys are cached, so the cost is not paid on every operation.
    /// Allowed: 100,000 - 600,000. Default value: 100,000.
    /// </summary>
    public int KdfIterations { get; set; }

    /// <summary>
    /// Whether values in the <see cref="StringEncryptionFormat.V1"/> format can still be decrypted
    /// when <see cref="Format"/> is <see cref="StringEncryptionFormat.V2"/>. It has no effect when <see cref="Format"/> is V1.
    /// The V1 format has no integrity check, so a modified value can be accepted as long as this is enabled.
    /// Disable it only after all existing values are re-encrypted in the V2 format.
    /// Default value: true.
    /// </summary>
    public bool AllowV1Decryption { get; set; }

    /// <summary>
    /// This constant is used to determine the keysize of the encryption algorithm.
    /// Only used by the <see cref="StringEncryptionFormat.V1"/> format (V2 always uses AES-256).
    /// Default value: 256.
    /// </summary>
    public int Keysize { get; set; }

    /// <summary>
    /// Default password to encrypt/decrypt texts.
    /// It's recommended to set to another value for security.
    /// Default value: "gsKnGZ041HLL4IM8"
    /// </summary>
    public string DefaultPassPhrase { get; set; }

    /// <summary>
    /// The initialization vector used by AES. It must be exactly 16 bytes, regardless of the <see cref="Keysize"/>.
    /// Only used by the <see cref="StringEncryptionFormat.V1"/> format (V2 uses a random IV for each value).
    /// Default value: Encoding.ASCII.GetBytes("jkE49230Tf093b42")
    /// </summary>
    public byte[] InitVectorBytes { get; set; }

    /// <summary>
    /// Default value: Encoding.ASCII.GetBytes("hgt!16kl")
    /// </summary>
    public byte[] DefaultSalt { get; set; }

    public AbpStringEncryptionOptions()
    {
        Format = StringEncryptionFormat.V1;
        KdfIterations = 100_000;
        AllowV1Decryption = true;
        Keysize = 256;
        DefaultPassPhrase = "gsKnGZ041HLL4IM8";
        InitVectorBytes = Encoding.ASCII.GetBytes("jkE49230Tf093b42");
        DefaultSalt = Encoding.ASCII.GetBytes("hgt!16kl");
    }
}
