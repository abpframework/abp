using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;

namespace Volo.Abp.Identity.AspNetCore;

public class AbpSignInManager : SignInManager<IdentityUser>
{
    protected AbpIdentityOptions AbpOptions { get; }
    protected ISettingProvider SettingProvider { get; }
    protected IdentityUserManager IdentityUserManager { get; }
    protected ICurrentTenant CurrentTenant { get; }
    protected IOptions<IdentityOptions> IdentityOptionsAccessor { get; }

    /// <summary>
    /// Set while <see cref="CallPreSignInCheckWithoutPasswordAsync"/> checks a user with a shared password.
    /// </summary>
    protected bool IsPasswordChangePeriodIgnored { get; set; }

    /// <summary>
    /// The user that an external login provider authenticated in the last <see cref="PasswordSignInAsync(string, string, bool, bool)"/> call.
    /// A shared user can have a record in several tenants, so use this user instead of finding the user by its name again.
    /// </summary>
    public IdentityUser ExternalLoginProviderUser { get; protected set; }

    public AbpSignInManager(
        IdentityUserManager userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<IdentityUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<IdentityUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<IdentityUser> confirmation,
        IOptions<AbpIdentityOptions> options,
        ISettingProvider settingProvider,
        ICurrentTenant currentTenant) : base(
        userManager,
        contextAccessor,
        claimsFactory,
        optionsAccessor,
        logger,
        schemes,
        confirmation)
    {
        AbpOptions = options.Value;
        SettingProvider = settingProvider;
        IdentityUserManager = userManager;
        CurrentTenant = currentTenant;
        IdentityOptionsAccessor = optionsAccessor;
    }

    public override async Task<SignInResult> PasswordSignInAsync(
        string userName,
        string password,
        bool isPersistent,
        bool lockoutOnFailure)
    {
        ExternalLoginProviderUser = null;

        IdentityUser user;
        foreach (var externalLoginProviderInfo in AbpOptions.ExternalLoginProviders.Values)
        {
            var externalLoginProvider = (IExternalLoginProvider)Context.RequestServices
                .GetRequiredService(externalLoginProviderInfo.Type);

            if (await externalLoginProvider.IsEnabledAsync() &&
                await externalLoginProvider.TryAuthenticateAsync(userName, password))
            {
                user = await FindByNameAsync(userName, externalLoginProviderInfo.Name);
                if (user == null)
                {
                    if (externalLoginProvider is IExternalLoginProviderWithPassword externalLoginProviderWithPassword)
                    {
                        user = await externalLoginProviderWithPassword.CreateUserAsync(userName, externalLoginProviderInfo.Name, password);
                    }
                    else
                    {
                        user = await externalLoginProvider.CreateUserAsync(userName, externalLoginProviderInfo.Name);
                    }
                }
                else
                {
                    using (CurrentTenant.Change(user.TenantId))
                    {
                        if (!await IdentityUserManager.IsLinkedToExternalLoginProviderAsync(user, externalLoginProviderInfo.Name) &&
                            !AbpOptions.AllowExternalLoginProvidersToLinkExistingUsers)
                        {
                            continue;
                        }
                    }

                    // The provider runs with the settings that authenticated the user, not the settings of the tenant of the user.
                    try
                    {
                        if (externalLoginProvider is IExternalLoginProviderWithPassword externalLoginProviderWithPassword)
                        {
                            await externalLoginProviderWithPassword.UpdateUserAsync(user, externalLoginProviderInfo.Name, password);
                        }
                        else
                        {
                            await externalLoginProvider.UpdateUserAsync(user, externalLoginProviderInfo.Name);
                        }
                    }
                    catch (ExternalLoginProviderKeyChangedException)
                    {
                        continue;
                    }
                }

                ExternalLoginProviderUser = user;

                using (CurrentTenant.Change(user.TenantId))
                {
                    await IdentityOptionsAccessor.SetAsync();

                    var error = await PreSignInCheck(user);
                    if (error != null)
                    {
                        if (user.IsActive &&
                            (user.ShouldChangePasswordOnNextLogin || await IdentityUserManager.ShouldPeriodicallyChangePasswordAsync(user)))
                        {
                            // The password change is checked before the confirmation and the lockout of the user.
                            return await base.PreSignInCheck(user) ?? AbpSignInResult.ExternalLoginPasswordChangeRequired;
                        }

                        return error;
                    }

                    return await SignInOrTwoFactorAsync(user, isPersistent);
                }
            }
        }

        user = await FindByNameAsync(userName);
        if (user == null)
        {
            return SignInResult.Failed;
        }

        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityOptionsAccessor.SetAsync();
            return await PasswordSignInAsync(user, password, isPersistent, lockoutOnFailure);
        }
    }

    public override async Task<SignInResult> ExternalLoginSignInAsync(string loginProvider, string providerKey, bool isPersistent, bool bypassTwoFactor)
    {
        var user = await FindByLoginAsync(loginProvider, providerKey);
        if (user == null)
        {
            return SignInResult.Failed;
        }

        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityOptionsAccessor.SetAsync();

            var error = await PreSignInCheck(user);
            if (error != null)
            {
                return error;
            }
            return await SignInOrTwoFactorAsync(user, isPersistent, loginProvider, bypassTwoFactor);
        }
    }

    public virtual async Task<IdentityUser> FindByEmailAsync(string email)
    {
        return await IdentityUserManager.FindSharedUserByEmailAsync(email);
    }

    /// <summary>
    /// Finds the user of an external login provider. When users are shared between tenants,
    /// the user that is linked to the provider is preferred.
    /// </summary>
    public virtual async Task<IdentityUser> FindByNameAsync(string userName, string loginProvider)
    {
        if (!IdentityUserManager.IsUserSharingEnabled())
        {
            return await FindByNameAsync(userName);
        }

        return await IdentityUserManager.FindSharedUserByNameAsync(userName, loginProvider);
    }

    public virtual async Task<IdentityUser> FindByNameAsync(string userName)
    {
        return await IdentityUserManager.FindSharedUserByNameAsync(userName);
    }

    public virtual async Task<IdentityUser> FindByLoginAsync(string loginProvider, string providerKey)
    {
        return await IdentityUserManager.FindSharedUserByLoginAsync(loginProvider, providerKey);
    }

    public override async Task<IdentityUser> GetTwoFactorAuthenticationUserAsync()
    {
        var result = await Context.AuthenticateAsync(IdentityConstants.TwoFactorUserIdScheme);
        if (result?.Principal == null)
        {
            return null;
        }

        var userId = result.Principal.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return await IdentityUserManager.FindSharedUserByIdAsync(userId);
    }

    public override async Task<SignInResult> TwoFactorSignInAsync(string provider, string code, bool isPersistent, bool rememberClient)
    {
        var user = await GetTwoFactorAuthenticationUserAsync();
        if (user == null)
        {
            return SignInResult.Failed;
        }

        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityOptionsAccessor.SetAsync();
            return await base.TwoFactorSignInAsync(provider, code, isPersistent, rememberClient);
        }
    }

    public override async Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
    {
        var user = await GetTwoFactorAuthenticationUserAsync();
        if (user == null)
        {
            return SignInResult.Failed;
        }

        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityOptionsAccessor.SetAsync();

            // Base TwoFactorRecoveryCodeSignInAsync does not invoke PreSignInCheck, which means
            // AbpSignInManager's IsActive / ShouldChangePassword checks would be bypassed. Run the
            // same pre-sign-in checks here so recovery-code sign-in has the same gating as the
            // regular two-factor sign-in path.
            var preSignInCheckResult = await PreSignInCheck(user);
            if (preSignInCheckResult != null)
            {
                return preSignInCheckResult;
            }

            return await base.TwoFactorRecoveryCodeSignInAsync(recoveryCode);
        }
    }

    /// <summary>
    /// This is to call the protection method PreSignInCheck
    /// </summary>
    /// <param name="user">The user</param>
    /// <returns>Null if the user should be allowed to sign in, otherwise the SignInResult why they should be denied.</returns>
    public virtual async Task<SignInResult> CallPreSignInCheckAsync(IdentityUser user)
    {
        return await PreSignInCheck(user);
    }

    /// <summary>
    /// Checks a user that is signed in without validating the password of this user, for example
    /// the user of another tenant or a linked user.
    /// With shared user accounts, the periodic password change is not checked: the password is synchronized
    /// to the other users of the account, but the time of the last password change is only set for the user
    /// that changed the password.
    /// </summary>
    /// <param name="user">The user</param>
    /// <returns>Null if the user should be allowed to sign in, otherwise the SignInResult why they should be denied.</returns>
    public virtual async Task<SignInResult> CallPreSignInCheckWithoutPasswordAsync(IdentityUser user)
    {
        var isPasswordChangePeriodIgnored = IsPasswordChangePeriodIgnored;
        IsPasswordChangePeriodIgnored = IdentityUserManager.IsUserSharingEnabled();
        try
        {
            return await PreSignInCheck(user);
        }
        finally
        {
            IsPasswordChangePeriodIgnored = isPasswordChangePeriodIgnored;
        }
    }

    protected override async Task<SignInResult> PreSignInCheck(IdentityUser user)
    {
        if (!user.IsActive)
        {
            Logger.LogWarning($"The user is not active therefore cannot login! (username: \"{user.UserName}\", id:\"{user.Id}\")");
            return SignInResult.NotAllowed;
        }

        if (user.ShouldChangePasswordOnNextLogin)
        {
            Logger.LogWarning($"The user should change password! (username: \"{user.UserName}\", id:\"{user.Id}\")");
            return SignInResult.NotAllowed;
        }

        if (!IsPasswordChangePeriodIgnored && await IdentityUserManager.ShouldPeriodicallyChangePasswordAsync(user))
        {
            return SignInResult.NotAllowed;
        }

        return await base.PreSignInCheck(user);
    }

    /// <summary>
    /// This is to call the protection method SignInOrTwoFactorAsync
    /// </summary>
    /// <param name="user"></param>
    /// <param name="isPersistent"></param>
    /// <param name="loginProvider"></param>
    /// <param name="bypassTwoFactor"></param>
    /// <returns></returns>
    public virtual async Task<SignInResult> CallSignInOrTwoFactorAsync(IdentityUser user, bool isPersistent, string loginProvider = null, bool bypassTwoFactor = false)
    {
        return await base.SignInOrTwoFactorAsync(user, isPersistent, loginProvider, bypassTwoFactor);
    }
}
