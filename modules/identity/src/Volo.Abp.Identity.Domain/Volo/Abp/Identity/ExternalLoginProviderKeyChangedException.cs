namespace Volo.Abp.Identity;

/// <summary>
/// Thrown when an external login provider authenticates a user that is linked to another identity of that provider.
/// </summary>
public class ExternalLoginProviderKeyChangedException : AbpException
{
    public string ProviderName { get; }

    public ExternalLoginProviderKeyChangedException(string providerName)
        : base($"The user is linked to another identity of the external login provider '{providerName}'.")
    {
        ProviderName = providerName;
    }
}
