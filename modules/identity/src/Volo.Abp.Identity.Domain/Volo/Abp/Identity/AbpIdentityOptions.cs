namespace Volo.Abp.Identity;

public class AbpIdentityOptions
{
    public ExternalLoginProviderDictionary ExternalLoginProviders { get; }

    /// <summary>
    /// When true, an external login provider can sign in an existing user with the same user name
    /// that isn't linked to that provider yet, and can link the user to another identity of that provider.
    /// Default: false.
    /// </summary>
    public bool AllowExternalLoginProvidersToLinkExistingUsers { get; set; }

    /// <summary>
    /// When true, the Account module doesn't let users whose <see cref="IdentityUser.IsExternal"/> is true reset their password.
    /// Default: false.
    /// </summary>
    public bool DisablePasswordResetForExternalUsers { get; set; }

    public AbpIdentityOptions()
    {
        ExternalLoginProviders = new ExternalLoginProviderDictionary();
    }
}
