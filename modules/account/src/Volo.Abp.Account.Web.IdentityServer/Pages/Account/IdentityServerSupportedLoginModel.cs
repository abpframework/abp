using Duende.IdentityModel;
using IdentityServer4.Events;
using IdentityServer4.Models;
using IdentityServer4.Services;
using IdentityServer4.Stores;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Volo.Abp.Account.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;

namespace Volo.Abp.Account.Web.Pages.Account;

[ExposeServices(typeof(LoginModel))]
public class IdentityServerSupportedLoginModel : LoginModel
{
    protected IIdentityServerInteractionService Interaction { get; }
    protected IClientStore ClientStore { get; }
    protected IEventService IdentityServerEvents { get; }

    public IdentityServerSupportedLoginModel(
        IAuthenticationSchemeProvider schemeProvider,
        IOptions<AbpAccountOptions> accountOptions,
        IOptions<IdentityOptions> identityOptions,
        IdentityDynamicClaimsPrincipalContributorCache identityDynamicClaimsPrincipalContributorCache,
        IIdentityServerInteractionService interaction,
        IClientStore clientStore,
        IEventService identityServerEvents,
        IWebHostEnvironment webHostEnvironment)
        : base(schemeProvider, accountOptions, identityOptions, identityDynamicClaimsPrincipalContributorCache, webHostEnvironment)
    {
        Interaction = interaction;
        ClientStore = clientStore;
        IdentityServerEvents = identityServerEvents;
    }

    public override async Task<IActionResult> OnGetAsync()
    {
        LoginInput = new LoginInputModel();

        var context = await Interaction.GetAuthorizationContextAsync(ReturnUrl);

        if (context != null)
        {
            // TODO: Find a proper cancel way.
            // ShowCancelButton = true;

            LoginInput.UserNameOrEmailAddress = context.LoginHint;

            //TODO: Reference AspNetCore MultiTenancy module and use options to get the tenant key!
            var tenant = context.Parameters[TenantResolverConsts.DefaultTenantKey];
            if (!string.IsNullOrEmpty(tenant))
            {
                CurrentTenant.Change(Guid.Parse(tenant));
                Response.Cookies.Append(TenantResolverConsts.DefaultTenantKey, tenant);
            }
        }

        if (context?.IdP != null)
        {
            LoginInput.UserNameOrEmailAddress = context.LoginHint;
            ExternalProviders = new[] { new ExternalProviderModel { AuthenticationScheme = context.IdP } };
            return Page();
        }

        var providers = await GetExternalProviders();
        ExternalProviders = providers.ToList();

        EnableLocalLogin = await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin);

        if (context?.Client?.ClientId != null)
        {
            var client = await ClientStore.FindEnabledClientByIdAsync(context?.Client?.ClientId);
            if (client != null)
            {
                EnableLocalLogin = client.EnableLocalLogin;

                if (client.IdentityProviderRestrictions != null && client.IdentityProviderRestrictions.Any())
                {
                    providers = providers.Where(provider => client.IdentityProviderRestrictions.Contains(provider.AuthenticationScheme)).ToList();
                }
            }
        }

        if (IsExternalLoginOnly)
        {
            return await base.OnPostExternalLogin(providers.First().AuthenticationScheme);
        }

        return Page();
    }

    protected override async Task<IActionResult> ShowExternalLoginErrorAsync(string message)
    {
        var result = await base.ShowExternalLoginErrorAsync(message);

        var context = await Interaction.GetAuthorizationContextAsync(ReturnUrl);
        if (context?.IdP != null)
        {
            ExternalProviders = ExternalProviders.Where(provider => provider.AuthenticationScheme == context.IdP).ToList();
            EnableLocalLogin = false;
        }

        if (context?.Client?.ClientId != null)
        {
            var client = await ClientStore.FindEnabledClientByIdAsync(context.Client.ClientId);
            if (client != null)
            {
                EnableLocalLogin = EnableLocalLogin && client.EnableLocalLogin;

                if (client.IdentityProviderRestrictions != null && client.IdentityProviderRestrictions.Any())
                {
                    ExternalProviders = ExternalProviders.Where(provider => client.IdentityProviderRestrictions.Contains(provider.AuthenticationScheme)).ToList();
                }
            }
        }

        return result;
    }

    public override async Task<IActionResult> OnPostAsync(string action)
    {
        var context = await Interaction.GetAuthorizationContextAsync(ReturnUrl);
        if (action == "Cancel")
        {
            if (context == null)
            {
                return Redirect("~/");
            }

            await Interaction.GrantConsentAsync(context, new ConsentResponse()
            {
                Error = AuthorizationError.AccessDenied
            });

            return Redirect(ReturnUrl);
        }

        await CheckLocalLoginAsync();

        ValidateModel();

        await IdentityOptions.SetAsync();

        ExternalProviders = await GetExternalProviders();

        EnableLocalLogin = await SettingProvider.IsTrueAsync(AccountSettingNames.EnableLocalLogin);

        await ReplaceEmailToUsernameOfInputIfNeeds();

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
            UserName = LoginInput.UserNameOrEmailAddress,
            ClientId = context?.Client?.ClientId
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
            Alerts.Danger(L["InvalidUserNameOrPassword"]);
            return Page();
        }

        //TODO: Find a way of getting user's id from the logged in user and do not query it again like that!
        var user = (SignInManager as AbpSignInManager)?.ExternalLoginProviderUser ??
                   await UserManager.FindSharedUserByNameAsync(LoginInput.UserNameOrEmailAddress) ??
                   await UserManager.FindSharedUserByEmailAsync(LoginInput.UserNameOrEmailAddress);

        Debug.Assert(user != null, nameof(user) + " != null");
        await IdentityServerEvents.RaiseAsync(new UserLoginSuccessEvent(user.UserName, user.Id.ToString(), user.UserName)); //TODO: Use user's name once implemented

        // Clear the dynamic claims cache. A shared user's cache entry belongs to the user's tenant.
        using (CurrentTenant.Change(user.TenantId))
        {
            await IdentityDynamicClaimsPrincipalContributorCache.ClearAsync(user.Id, user.TenantId);
        }

        return await RedirectSafelyAsync(ReturnUrl, ReturnUrlHash);
    }

    public override async Task<IActionResult> OnPostExternalLogin(string provider)
    {
        if (AccountOptions.WindowsAuthenticationSchemeName == provider)
        {
            return await ProcessWindowsLoginAsync();
        }

        return await base.OnPostExternalLogin(provider);
    }

    protected virtual async Task<IActionResult> ProcessWindowsLoginAsync()
    {
        var result = await HttpContext.AuthenticateAsync(AccountOptions.WindowsAuthenticationSchemeName);
        if (result.Succeeded)
        {
            var props = new AuthenticationProperties()
            {
                RedirectUri = Url.Page("./Login", pageHandler: "ExternalLoginCallback", values: new { ReturnUrl, ReturnUrlHash }),
                Items =
                    {
                        {
                            "LoginProvider", AccountOptions.WindowsAuthenticationSchemeName
                        },
                    }
            };

            var id = new ClaimsIdentity(AccountOptions.WindowsAuthenticationSchemeName);
            id.AddClaim(new Claim(ClaimTypes.NameIdentifier, result.Principal.FindFirstValue(ClaimTypes.PrimarySid)));
            id.AddClaim(new Claim(ClaimTypes.Name, result.Principal.FindFirstValue(ClaimTypes.Name)));

            await HttpContext.SignInAsync(IdentityConstants.ExternalScheme, new ClaimsPrincipal(id), props);

            return Redirect(props.RedirectUri);
        }

        return Challenge(AccountOptions.WindowsAuthenticationSchemeName);
    }
}
