using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Volo.Abp.Account.Settings;
using Volo.Abp.Auditing;
using Volo.Abp.Identity;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Security.Claims;
using Volo.Abp.Settings;
using Volo.Abp.Validation;
using IdentityUser = Volo.Abp.Identity.IdentityUser;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Volo.Abp.Account.Web.Pages.Account;

public class LoginModel : AccountPageModel
{
    [HiddenInput]
    [BindProperty(SupportsGet = true)]
    public string ReturnUrl { get; set; }

    [HiddenInput]
    [BindProperty(SupportsGet = true)]
    public string ReturnUrlHash { get; set; }

    [BindProperty]
    public LoginInputModel LoginInput { get; set; }

    public bool EnableLocalLogin { get; set; }

    //TODO: Why there is an ExternalProviders if only the VisibleExternalProviders is used.
    public IEnumerable<ExternalProviderModel> ExternalProviders { get; set; }
    public IEnumerable<ExternalProviderModel> VisibleExternalProviders => ExternalProviders.Where(x => !String.IsNullOrWhiteSpace(x.DisplayName));

    public bool IsExternalLoginOnly => EnableLocalLogin == false && ExternalProviders?.Count() == 1;
    public string ExternalLoginScheme => IsExternalLoginOnly ? ExternalProviders?.SingleOrDefault()?.AuthenticationScheme : null;

    //Optional IdentityServer services
    //public IIdentityServerInteractionService Interaction { get; set; }
    //public IClientStore ClientStore { get; set; }
    //public IEventService IdentityServerEvents { get; set; }

    protected IAuthenticationSchemeProvider SchemeProvider { get; }
    protected AbpAccountOptions AccountOptions { get; }
    protected IOptions<IdentityOptions> IdentityOptions { get; }
    protected IdentityDynamicClaimsPrincipalContributorCache IdentityDynamicClaimsPrincipalContributorCache { get; }
    protected IWebHostEnvironment WebHostEnvironment { get; }
    public bool ShowCancelButton { get; set; }
    public bool ShowRequireMigrateSeedMessage { get; set; }

    public LoginModel(
        IAuthenticationSchemeProvider schemeProvider,
        IOptions<AbpAccountOptions> accountOptions,
        IOptions<IdentityOptions> identityOptions,
        IdentityDynamicClaimsPrincipalContributorCache identityDynamicClaimsPrincipalContributorCache,
        IWebHostEnvironment webHostEnvironment)
    {
        SchemeProvider = schemeProvider;
        IdentityOptions = identityOptions;
        AccountOptions = accountOptions.Value;
        IdentityDynamicClaimsPrincipalContributorCache = identityDynamicClaimsPrincipalContributorCache;
        WebHostEnvironment = webHostEnvironment;
    }

    public virtual async Task<IActionResult> OnGetAsync()
    {
        LoginInput ??= new LoginInputModel();

        ExternalProviders = await GetExternalProviders();

        EnableLocalLogin = await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin);

        if (IsExternalLoginOnly)
        {
            return await OnPostExternalLogin(ExternalProviders.First().AuthenticationScheme);
        }

        return Page();
    }

    public virtual async Task<IActionResult> OnPostAsync(string action)
    {
        await CheckLocalLoginAsync();

        ValidateModel();

        ExternalProviders = await GetExternalProviders();

        EnableLocalLogin = await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin);

        await ReplaceEmailToUsernameOfInputIfNeeds();

        await IdentityOptions.SetAsync();

        var result = await SignInManager.PasswordSignInAsync(
            LoginInput.UserNameOrEmailAddress,
            LoginInput.Password,
            LoginInput.RememberMe,
            true
        );

        await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext()
        {
            Identity = IdentitySecurityLogIdentityConsts.Identity,
            Action = result.ToIdentitySecurityLogAction(),
            UserName = LoginInput.UserNameOrEmailAddress
        });

        if (result.RequiresTwoFactor)
        {
            return await TwoFactorLoginResultAsync();
        }

        if (result.IsLockedOut)
        {
            Alerts.Warning(L["UserLockedOutMessage"]);
            return Page();
        }

        if (result is AbpSignInResult { IsExternalLoginPasswordChangeRequired: true })
        {
            Alerts.Warning(L["ExternalLoginPasswordChangeRequired"]);
            return Page();
        }

        if (result.IsNotAllowed)
        {
            var notAllowedUser = (SignInManager as AbpSignInManager)?.ExternalLoginProviderUser ??
                                 await UserManager.FindSharedUserByNameAsync(LoginInput.UserNameOrEmailAddress) ??
                                 await UserManager.FindSharedUserByEmailAsync(LoginInput.UserNameOrEmailAddress);
            if (notAllowedUser != null)
            {
                using (CurrentTenant.Change(notAllowedUser.TenantId))
                {
                    await IdentityOptions.SetAsync();
                    if (notAllowedUser.IsActive && await UserManager.IsLockedOutAsync(notAllowedUser))
                    {
                        Alerts.Warning(L["UserLockedOutMessage"]);
                        return Page();
                    }

                    // The password is only checked if the password change is the reason of the rejection.
                    // The user may be authenticated by an external login provider otherwise.
                    if (notAllowedUser.IsActive &&
                        await SignInManager.CanSignInAsync(notAllowedUser) &&
                        (notAllowedUser.ShouldChangePasswordOnNextLogin ||
                            await UserManager.ShouldPeriodicallyChangePasswordAsync(notAllowedUser)) &&
                        !await UserManager.CheckPasswordAsync(notAllowedUser, LoginInput.Password))
                    {
                        Alerts.Danger(L["InvalidUserNameOrPassword"]);
                        return Page();
                    }
                }
            }

            Alerts.Warning(L["LoginIsNotAllowed"]);
            return Page();
        }

        if (!result.Succeeded)
        {
            if (LoginInput.UserNameOrEmailAddress == IdentityDataSeedContributor.AdminUserNameDefaultValue &&
                WebHostEnvironment.IsDevelopment())
            {
                var adminUser = await UserManager.FindByNameAsync(IdentityDataSeedContributor.AdminUserNameDefaultValue);
                if (adminUser == null)
                {
                    ShowRequireMigrateSeedMessage = true;
                    return Page();
                }
            }

            Alerts.Danger(L["InvalidUserNameOrPassword"]);
            return Page();
        }

        //TODO: Find a way of getting user's id from the logged in user and do not query it again like that!
        var user = (SignInManager as AbpSignInManager)?.ExternalLoginProviderUser ??
                   await UserManager.FindSharedUserByNameAsync(LoginInput.UserNameOrEmailAddress) ??
                   await UserManager.FindSharedUserByEmailAsync(LoginInput.UserNameOrEmailAddress);

        Debug.Assert(user != null, nameof(user) + " != null");

        // Clear the dynamic claims cache. A shared user's cache entry belongs to the user's tenant.
        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityDynamicClaimsPrincipalContributorCache.ClearAsync(user.Id, user.TenantId);
        }

        return await RedirectSafelyAsync(ReturnUrl, ReturnUrlHash);
    }

    /// <summary>
    /// Override this method to add 2FA for your application.
    /// </summary>
    protected virtual Task<IActionResult> TwoFactorLoginResultAsync()
    {
        throw new NotImplementedException();
    }

    protected virtual async Task<List<ExternalProviderModel>> GetExternalProviders()
    {
        var schemes = await SchemeProvider.GetAllSchemesAsync();

        return schemes
            .Where(x => x.DisplayName != null || x.Name.Equals(AccountOptions.WindowsAuthenticationSchemeName, StringComparison.OrdinalIgnoreCase))
            .Select(x => new ExternalProviderModel
            {
                DisplayName = x.DisplayName,
                AuthenticationScheme = x.Name
            })
            .ToList();
    }

    public virtual async Task<IActionResult> OnPostExternalLogin(string provider)
    {
        var redirectUrl = Url.Page("./Login", pageHandler: "ExternalLoginCallback", values: new { ReturnUrl, ReturnUrlHash });
        var properties = SignInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        properties.Items["scheme"] = provider;

        return await Task.FromResult(Challenge(properties, provider));
    }

    public virtual async Task<IActionResult> OnGetExternalLoginCallbackAsync([DisableAuditing] string returnUrl = "", [DisableAuditing] string returnUrlHash = "", string remoteError = null)
    {
        //TODO: Did not implemented Identity Server 4 sample for this method (see ExternalLoginCallback in Quickstart of IDS4 sample)
        /* Also did not implement these:
         * - Logout(string logoutId)
         */

        if (remoteError != null)
        {
            Logger.LogWarning($"External login callback error: {remoteError}");
            return RedirectToPage("./Login");
        }

        await IdentityOptions.SetAsync();

        var loginInfo = await SignInManager.GetExternalLoginInfoAsync();
        if (loginInfo == null)
        {
            Logger.LogWarning("External login info is not available");
            return RedirectToPage("./Login");
        }

        var result = await SignInManager.ExternalLoginSignInAsync(
            loginInfo.LoginProvider,
            loginInfo.ProviderKey,
            isPersistent: false,
            bypassTwoFactor: true
        );

        if (result.IsLockedOut || result.IsNotAllowed)
        {
            await SaveExternalLoginSecurityLogAsync(result.ToIdentitySecurityLogAction(),
                await UserManager.FindSharedUserByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey));
        }

        if (result.IsLockedOut)
        {
            Logger.LogWarning($"External login callback error: user is locked out!");
            return await ShowExternalLoginErrorAsync(L["UserLockedOutMessage"]);
        }

        if (result.IsNotAllowed)
        {
            Logger.LogWarning($"External login callback error: user is not allowed!");
            return await ShowExternalLoginErrorAsync(L["LoginIsNotAllowed"]);
        }

        IdentityUser user;
        if (result.Succeeded)
        {
            user = await UserManager.FindSharedUserByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
            await SaveExternalLoginSecurityLogAsync(IdentitySecurityLogActionConsts.LoginSucceeded, user);

            if (user != null)
            {
                // Clear the dynamic claims cache. A shared user's cache entry belongs to the user's tenant.
                using (CurrentTenant.Change(user.TenantId))
                {
                    await IdentityDynamicClaimsPrincipalContributorCache.ClearAsync(user.Id, user.TenantId);
                }
            }

            return await RedirectSafelyAsync(returnUrl, returnUrlHash);
        }

        //TODO: Handle other cases for result!

        var email = loginInfo.Principal.FindFirstValue(AbpClaimTypes.Email) ?? loginInfo.Principal.FindFirstValue(ClaimTypes.Email);
        if (email.IsNullOrWhiteSpace())
        {
            return RedirectToPage("./Register", new {
                IsExternalLogin = true,
                ExternalLoginAuthSchema = loginInfo.LoginProvider,
                ReturnUrl = returnUrl
            });
        }

        user = await UserManager.FindByEmailAsync(email);
        if (user == null)
        {
            return RedirectToPage("./Register", new {
                IsExternalLogin = true,
                ExternalLoginAuthSchema = loginInfo.LoginProvider,
                ReturnUrl = returnUrl
            });
        }

        var signInCheckResult = await CheckUserSignInAsync(user);
        if (signInCheckResult != null)
        {
            await SaveExternalLoginSecurityLogAsync(signInCheckResult.ToIdentitySecurityLogAction(), user);

            if (signInCheckResult.IsLockedOut)
            {
                Logger.LogWarning($"External login callback error: user is locked out!");
                return await ShowExternalLoginErrorAsync(L["UserLockedOutMessage"]);
            }

            Logger.LogWarning($"External login callback error: user is not allowed!");
            return await ShowExternalLoginErrorAsync(L["LoginIsNotAllowed"]);
        }

        if (await UserManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey) == null)
        {
            if (!AccountOptions.LinkExternalLoginsToUnconfirmedUsersByEmail && !user.EmailConfirmed && await UserManager.HasPasswordAsync(user))
            {
                await SaveExternalLoginSecurityLogAsync(IdentitySecurityLogActionConsts.LoginNotAllowed, user);
                Logger.LogWarning($"External login callback error: the email address of the user is not confirmed!");
                return await ShowExternalLoginErrorAsync(L["LoginIsNotAllowed"]);
            }

            CheckIdentityErrors(await UserManager.AddLoginAsync(user, loginInfo));
        }

        await SignInManager.SignInAsync(user, false);

        await SaveExternalLoginSecurityLogAsync(IdentitySecurityLogActionConsts.LoginSucceeded, user);

        // Clear the dynamic claims cache.
        await IdentityDynamicClaimsPrincipalContributorCache.ClearAsync(user.Id, user.TenantId);

        return await RedirectSafelyAsync(returnUrl, returnUrlHash);
    }

    protected virtual async Task<IActionResult> ShowExternalLoginErrorAsync(string message)
    {
        Alerts.Danger(message);
        LoginInput ??= new LoginInputModel();
        ExternalProviders = await GetExternalProviders();
        EnableLocalLogin = await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin);
        return Page();
    }

    protected virtual async Task SaveExternalLoginSecurityLogAsync(string action, IdentityUser user)
    {
        var context = new IdentitySecurityLogContext
        {
            Identity = IdentitySecurityLogIdentityConsts.IdentityExternal,
            Action = action,
            UserName = user?.UserName
        };

        if (user == null)
        {
            await IdentitySecurityLogManager.SaveAsync(context);
            return;
        }

        // Log as the account itself: the request may carry another user's session, and a shared user can come from another tenant.
        using (LazyServiceProvider.LazyGetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity())))
        {
            if (user.TenantId == CurrentTenant.Id)
            {
                await IdentitySecurityLogManager.SaveAsync(context);
                return;
            }

            using (CurrentTenant.Change(user.TenantId))
            {
                await IdentitySecurityLogManager.SaveAsync(context);
            }
        }
    }

    protected virtual async Task ReplaceEmailToUsernameOfInputIfNeeds()
    {
        if (!ValidationHelper.IsValidEmailAddress(LoginInput.UserNameOrEmailAddress))
        {
            return;
        }

        var userByUsername = await UserManager.FindByNameAsync(LoginInput.UserNameOrEmailAddress);
        if (userByUsername != null)
        {
            return;
        }

        var userByEmail = await UserManager.FindByEmailAsync(LoginInput.UserNameOrEmailAddress);
        if (userByEmail == null)
        {
            return;
        }

        LoginInput.UserNameOrEmailAddress = userByEmail.UserName;
    }

    protected virtual async Task CheckLocalLoginAsync()
    {
        // Use the login entry point's settings because a shared identity can belong to multiple tenants.
        if (!await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin))
        {
            throw new UserFriendlyException(L["LocalLoginDisabledMessage"]);
        }
    }

    public class LoginInputModel
    {
        [Required]
        [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxEmailLength))]
        public string UserNameOrEmailAddress { get; set; }

        [Required]
        [DynamicStringLength(typeof(IdentityUserConsts), nameof(IdentityUserConsts.MaxPasswordLength))]
        [DataType(DataType.Password)]
        [DisableAuditing]
        public string Password { get; set; }

        public bool RememberMe { get; set; }
    }

    public class ExternalProviderModel
    {
        public string DisplayName { get; set; }
        public string AuthenticationScheme { get; set; }
    }
}
