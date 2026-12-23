namespace Volo.Abp.Account.Web;

public class AbpAccountOptions
{
    /// <summary>
    /// Default value: "Windows".
    /// </summary>
    public string WindowsAuthenticationSchemeName { get; set; }

    /// <summary>
    /// When true, the first external login of a user is linked to the local user with the same email address
    /// even if that user has a password and the email address isn't confirmed.
    /// Default: false.
    /// </summary>
    public bool LinkExternalLoginsToUnconfirmedUsersByEmail { get; set; }

    public AbpAccountOptions()
    {
        //TODO: This makes us depend on the Microsoft.AspNetCore.Server.IISIntegration package.
        WindowsAuthenticationSchemeName = "Windows"; //Microsoft.AspNetCore.Server.IISIntegration.IISDefaults.AuthenticationScheme;
    }
}
