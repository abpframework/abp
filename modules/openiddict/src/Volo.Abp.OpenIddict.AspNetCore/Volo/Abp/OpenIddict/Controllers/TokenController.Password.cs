using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Settings;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.Settings;
using Volo.Abp.Uow;
using Volo.Abp.Validation;
using IdentityUser = Volo.Abp.Identity.IdentityUser;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Volo.Abp.OpenIddict.Controllers;

public partial class TokenController
{
    protected IServiceScopeFactory ServiceScopeFactory => LazyServiceProvider.LazyGetRequiredService<IServiceScopeFactory>();
    protected ITenantConfigurationProvider TenantConfigurationProvider=> LazyServiceProvider.LazyGetRequiredService<ITenantConfigurationProvider>();
    protected IOptions<AbpIdentityOptions> AbpIdentityOptions => LazyServiceProvider.LazyGetRequiredService<IOptions<AbpIdentityOptions>>();
    protected IOptions<IdentityOptions> IdentityOptions => LazyServiceProvider.LazyGetRequiredService<IOptions<IdentityOptions>>();
    protected IdentitySecurityLogManager IdentitySecurityLogManager => LazyServiceProvider.LazyGetRequiredService<IdentitySecurityLogManager>();

    protected ISettingProvider SettingProvider => LazyServiceProvider.LazyGetRequiredService<ISettingProvider>();
    protected IdentityDynamicClaimsPrincipalContributorCache IdentityDynamicClaimsPrincipalContributorCache => LazyServiceProvider.LazyGetRequiredService<IdentityDynamicClaimsPrincipalContributorCache>();

    [UnitOfWork]
    protected virtual async Task<IActionResult> HandlePasswordAsync(OpenIddictRequest request)
    {
        using (var scope = ServiceScopeFactory.CreateScope())
        {
            var tenant = await TenantConfigurationProvider.GetAsync(saveResolveResult: false);

            using (CurrentTenant.Change(tenant?.Id))
            {
                await ReplaceEmailToUsernameOfInputIfNeeds(request);

                IdentityUser user = null;

                if (AbpIdentityOptions.Value.ExternalLoginProviders.Any())
                {
                    foreach (var externalLoginProviderInfo in AbpIdentityOptions.Value.ExternalLoginProviders.Values)
                    {
                        var externalLoginProvider = (IExternalLoginProvider)scope.ServiceProvider
                            .GetRequiredService(externalLoginProviderInfo.Type);

                        if (await externalLoginProvider.IsEnabledAsync() &&
                            await externalLoginProvider.TryAuthenticateAsync(request.Username, request.Password))
                        {
                            user = await UserManager.FindSharedUserByNameAsync(request.Username, externalLoginProviderInfo.Name);
                            if (user == null)
                            {
                                user = externalLoginProvider is IExternalLoginProviderWithPassword externalLoginProviderWithPassword
                                    ? await externalLoginProviderWithPassword.CreateUserAsync(request.Username, externalLoginProviderInfo.Name, request.Password)
                                    : await externalLoginProvider.CreateUserAsync(request.Username, externalLoginProviderInfo.Name);
                            }
                            else
                            {
                                using (CurrentTenant.Change(user.TenantId))
                                {
                                    if (!await UserManager.IsLinkedToExternalLoginProviderAsync(user, externalLoginProviderInfo.Name) &&
                                        !AbpIdentityOptions.Value.AllowExternalLoginProvidersToLinkExistingUsers)
                                    {
                                        user = null;
                                        continue;
                                    }
                                }

                                // The provider runs with the settings that authenticated the user, not the settings of the tenant of the user.
                                try
                                {
                                    if (externalLoginProvider is IExternalLoginProviderWithPassword externalLoginProviderWithPassword)
                                    {
                                        await externalLoginProviderWithPassword.UpdateUserAsync(user, externalLoginProviderInfo.Name, request.Password);
                                    }
                                    else
                                    {
                                        await externalLoginProvider.UpdateUserAsync(user, externalLoginProviderInfo.Name);
                                    }
                                }
                                catch (ExternalLoginProviderKeyChangedException)
                                {
                                    user = null;
                                    continue;
                                }
                            }

                            using (CurrentTenant.Change(user.TenantId))
                            {
                                return await HandleExternalLoginAsync(request, user);
                            }
                        }
                    }
                }

                await IdentityOptions.SetAsync();

                user = await UserManager.FindSharedUserByNameAsync(request.Username);
                if (user == null)
                {
                    Logger.LogInformation("No user found matching username: {username}", request.Username);

                    var properties = new AuthenticationProperties(new Dictionary<string, string>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "Invalid username or password!"
                    });

                    await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext()
                    {
                        Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                        Action = OpenIddictSecurityLogActionConsts.LoginInvalidUserName,
                        UserName = request.Username,
                        ClientId = request.ClientId
                    });

                    return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                }

                using (CurrentTenant.Change(user.TenantId))
                {
                    await IdentityOptions.SetAsync();

                    var result = await SignInManager.CheckPasswordSignInAsync(user, request.Password, true);
                    if (!result.Succeeded)
                    {
                        await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
                        {
                            Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                            Action = result.ToIdentitySecurityLogAction(),
                            UserName = request.Username,
                            ClientId = request.ClientId
                        });

                        var errorCode = OpenIddictConstants.Errors.InvalidGrant;
                        string errorDescription;

                        if (result.IsLockedOut)
                        {
                            Logger.LogInformation("Authentication failed for username: {username}, reason: locked out", request.Username);
                            errorCode = AbpOpenIddictErrors.AccountLocked;
                            errorDescription = "The user account has been locked out due to invalid login attempts. Please wait a while and try again.";
                        }
                        else if (result.IsNotAllowed)
                        {
                            if (!await UserManager.CheckPasswordAsync(user, request.Password))
                            {
                                Logger.LogInformation("Authentication failed for username: {username}, reason: invalid credentials", request.Username);
                                errorDescription = "Invalid username or password!";
                            }
                            else
                            {
                                Logger.LogInformation("Authentication failed for username: {username}, reason: not allowed", request.Username);

                                if (await PreSignInCheckAsync(user))
                                {
                                    if (user.ShouldChangePasswordOnNextLogin)
                                    {
                                        return await HandleShouldChangePasswordOnNextLoginAsync(request, user, request.Password);
                                    }

                                    if (await UserManager.ShouldPeriodicallyChangePasswordAsync(user))
                                    {
                                        return await HandlePeriodicallyChangePasswordAsync(request, user, request.Password);
                                    }
                                }

                                if (user.IsActive && await SignInManager.CanSignInAsync(user) && await UserManager.IsLockedOutAsync(user))
                                {
                                    errorCode = AbpOpenIddictErrors.AccountLocked;
                                    errorDescription = "The user account has been locked out due to invalid login attempts. Please wait a while and try again.";
                                }
                                else if (user.IsActive)
                                {
                                    return await HandleConfirmUserAsync(request, user);
                                }
                                else
                                {
                                    errorCode = AbpOpenIddictErrors.AccountInactive;
                                    errorDescription = "You are not allowed to login! Your account is inactive or needs to confirm your email/phone number.";
                                }
                            }
                        }
                        else
                        {
                            Logger.LogInformation("Authentication failed for username: {username}, reason: invalid credentials", request.Username);
                            errorDescription = "Invalid username or password!";
                        }

                        var properties = new AuthenticationProperties(new Dictionary<string, string>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = errorCode,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = errorDescription
                        });

                        return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                    }

                    if (await IsTfaEnabledAsync(user))
                    {
                        return await HandleTwoFactorLoginAsync(request, user);
                    }

                    return await SetSuccessResultAsync(request, user);
                }
            }
        }
    }

    protected virtual async Task<IActionResult> HandleExternalLoginAsync(OpenIddictRequest request, IdentityUser user)
    {
        await IdentityOptions.SetAsync();

        if (!await PreSignInCheckAsync(user))
        {
            var canSignIn = await SignInManager.CanSignInAsync(user);
            var isLockedOut = user.IsActive && canSignIn && await UserManager.IsLockedOutAsync(user);

            await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
            {
                Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                Action = isLockedOut ? OpenIddictSecurityLogActionConsts.LoginLockedout : OpenIddictSecurityLogActionConsts.LoginNotAllowed,
                UserName = request.Username,
                ClientId = request.ClientId
            });

            if (isLockedOut)
            {
                Logger.LogInformation("Authentication failed for username: {username}, reason: locked out", request.Username);

                return Forbid(new AuthenticationProperties(new Dictionary<string, string>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = AbpOpenIddictErrors.AccountLocked,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The user account has been locked out due to invalid login attempts. Please wait a while and try again."
                }), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }

            Logger.LogInformation("Authentication failed for username: {username}, reason: not allowed", request.Username);

            if (user.IsActive && !canSignIn)
            {
                return await HandleConfirmUserAsync(request, user);
            }

            return Forbid(new AuthenticationProperties(new Dictionary<string, string>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = AbpOpenIddictErrors.AccountInactive,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "You are not allowed to login! Your account is inactive or needs to confirm your email/phone number."
            }), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // The change password challenge is not returned, because the password of the external login provider can't be used to change the local password.
        if (user.ShouldChangePasswordOnNextLogin || await UserManager.ShouldPeriodicallyChangePasswordAsync(user))
        {
            Logger.LogInformation("Authentication failed for username: {username}, reason: {reason}", request.Username, AbpErrorDescriptionConsts.ExternalLoginPasswordChangeRequired);

            await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
            {
                Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                Action = OpenIddictSecurityLogActionConsts.LoginNotAllowed,
                UserName = request.Username,
                ClientId = request.ClientId
            });

            return Forbid(new AuthenticationProperties(new Dictionary<string, string>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = AbpErrorDescriptionConsts.ExternalLoginPasswordChangeRequired
            }), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        if (await IsTfaEnabledAsync(user))
        {
            return await HandleTwoFactorLoginAsync(request, user);
        }

        return await SetSuccessResultAsync(request, user);
    }

    protected virtual async Task ReplaceEmailToUsernameOfInputIfNeeds(OpenIddictRequest request)
    {
        if (!ValidationHelper.IsValidEmailAddress(request.Username))
        {
            return;
        }

        var userByUsername = await UserManager.FindSharedUserByNameAsync(request.Username);
        if (userByUsername != null)
        {
            return;
        }

        var userByEmail = await UserManager.FindSharedUserByEmailAsync(request.Username);
        if (userByEmail == null)
        {
            return;
        }

        request.Username = userByEmail.UserName;
    }

    protected virtual async Task<IActionResult> HandleTwoFactorLoginAsync(OpenIddictRequest request, IdentityUser user)
    {
        var recoveryCode = request.GetParameter("RecoveryCode")?.ToString();
        if (!recoveryCode.IsNullOrWhiteSpace())
        {
            var result = await UserManager.RedeemTwoFactorRecoveryCodeAsync(user, recoveryCode);
            if (result.Succeeded)
            {
                return await SetSuccessResultAsync(request, user);
            }

            return await RollbackAndCreateInvalidGrantResultAsync("Invalid recovery code!");
        }

        var twoFactorProvider = request.GetParameter("TwoFactorProvider")?.ToString();
        var twoFactorCode = request.GetParameter("TwoFactorCode")?.ToString();
        if (!twoFactorProvider.IsNullOrWhiteSpace() && !twoFactorCode.IsNullOrWhiteSpace())
        {
            var providers = await UserManager.GetValidTwoFactorProvidersAsync(user);
            if (providers.Contains(twoFactorProvider) && await UserManager.VerifyTwoFactorTokenAsync(user, twoFactorProvider, twoFactorCode))
            {
                return await SetSuccessResultAsync(request, user);
            }

            var accessFailedResult = await UserManager.AccessFailedAsync(user);
            if (!accessFailedResult.Succeeded)
            {
                return await RollbackAndCreateInvalidGrantResultAsync("Invalid username or password!");
            }

            Logger.LogInformation("Authentication failed for username: {username}, reason: InvalidAuthenticatorCode", request.Username);

            var properties = new AuthenticationProperties(new Dictionary<string, string>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "Invalid authenticator code!"
            });

            return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }
        else
        {
            Logger.LogInformation("Authentication failed for username: {username}, reason: RequiresTwoFactor", request.Username);
            var twoFactorToken = await UserManager.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, nameof(SignInResult.RequiresTwoFactor));

            await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
            {
                Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                Action = OpenIddictSecurityLogActionConsts.LoginRequiresTwoFactor,
                UserName = request.Username,
                ClientId = request.ClientId
            });

            var properties = new AuthenticationProperties(
                items: new Dictionary<string, string>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = AbpErrorDescriptionConsts.RequiresTwoFactor
                },
                parameters: new Dictionary<string, object>
                {
                    ["userId"] = user.Id.ToString("N"),
                    ["twoFactorToken"] = twoFactorToken
                });

            return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }
    }

    protected virtual async Task<IActionResult> HandleShouldChangePasswordOnNextLoginAsync(OpenIddictRequest request, IdentityUser user, string currentPassword)
    {
        return await HandleChangePasswordAsync(request, user, currentPassword, ChangePasswordType.ShouldChangePasswordOnNextLogin);
    }

    protected virtual async Task<IActionResult> HandlePeriodicallyChangePasswordAsync(OpenIddictRequest request, IdentityUser user, string currentPassword)
    {
        return await HandleChangePasswordAsync(request, user, currentPassword, ChangePasswordType.PeriodicallyChangePassword);
    }

    protected virtual async Task<IActionResult> HandleChangePasswordAsync(OpenIddictRequest request, IdentityUser user, string currentPassword, ChangePasswordType changePasswordType)
    {
        var changePasswordToken = request.GetParameter("ChangePasswordToken")?.ToString();
        var newPassword = request.GetParameter("NewPassword")?.ToString();
        if (!changePasswordToken.IsNullOrWhiteSpace() && !currentPassword.IsNullOrWhiteSpace() && !newPassword.IsNullOrWhiteSpace())
        {
            if (await UserManager.VerifyUserTokenAsync(user, TokenOptions.DefaultProvider, changePasswordType.ToString(), changePasswordToken))
            {
                IdentityResult changePasswordResult;
                try
                {
                    // The OAuth 2.0 specification restricts the charset of the error_description parameter.
                    using (CultureHelper.Use("en"))
                    {
                        changePasswordResult = await UserManager.ChangePasswordAsync(user, currentPassword, newPassword);
                    }
                }
                catch (AbpIdentityResultException exception)
                {
                    changePasswordResult = exception.IdentityResult;
                }

                if (changePasswordResult.Succeeded)
                {
                    await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
                    {
                        Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                        Action = IdentitySecurityLogActionConsts.ChangePassword,
                        UserName = request.Username,
                        ClientId = request.ClientId
                    });

                    if (changePasswordType == ChangePasswordType.ShouldChangePasswordOnNextLogin)
                    {
                        user.SetShouldChangePasswordOnNextLogin(false);
                    }

                    var updateUserResult = await UserManager.UpdateAsync(user);
                    if (!updateUserResult.Succeeded)
                    {
                        return await RollbackAndCreateInvalidGrantResultAsync("Invalid username or password!");
                    }

                    if (await IsTfaEnabledAsync(user))
                    {
                        return await HandleTwoFactorLoginAsync(request, user);
                    }

                    return await SetSuccessResultAsync(request, user);
                }
                else
                {
                    Logger.LogInformation("ChangePassword failed for username: {username}, reason: {changePasswordResult}", request.Username, changePasswordResult.Errors.Select(x => x.Description).JoinAsString(", "));

                    var result = await RollbackAndCreateInvalidGrantResultAsync(
                        changePasswordResult.Errors.Select(x => x.Description).JoinAsString(", "));

                    var errorCodes = changePasswordResult.Errors.Select(x => x.Code).Where(x => !x.IsNullOrWhiteSpace()).ToArray();
                    if (errorCodes.Any() && result is ForbidResult { Properties: not null } forbidResult)
                    {
                        forbidResult.Properties.SetParameter("passwordErrorCodes", errorCodes);
                    }

                    return result;
                }
            }
            else
            {
                Logger.LogInformation("Authentication failed for username: {username}, reason: InvalidAuthenticatorCode", request.Username);

                var properties = new AuthenticationProperties(new Dictionary<string, string>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "Invalid authenticator code!"
                });

                return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }
        }
        else
        {
            Logger.LogInformation($"Authentication failed for username: {{{request.Username}}}, reason: {{{changePasswordType.ToString()}}}");

            await IdentitySecurityLogManager.SaveAsync(new IdentitySecurityLogContext
            {
                Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                Action = OpenIddictSecurityLogActionConsts.LoginNotAllowed,
                UserName = request.Username,
                ClientId = request.ClientId
            });

            var properties = new AuthenticationProperties(
                items: new Dictionary<string, string>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = changePasswordType.ToString()
                },
                parameters: new Dictionary<string, object>
                {
                    ["userId"] = user.Id.ToString("N"),
                    ["changePasswordToken"] = await UserManager.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, changePasswordType.ToString())
                });

            return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }
    }

    protected virtual Task<IActionResult> HandleConfirmUserAsync(OpenIddictRequest request, IdentityUser user)
    {
        Logger.LogInformation($"{request.Username} needs to confirm email/phone number");

        var properties = new AuthenticationProperties(
            items: new Dictionary<string, string>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = AbpErrorDescriptionConsts.RequiresConfirmUser
            },
            parameters: new Dictionary<string, object>
            {
                ["userId"] = user.Id.ToString("N"),
                ["email"] = user.Email,
                ["phoneNumber"] = user.PhoneNumber ?? ""
            });

        return Task.FromResult<IActionResult>(Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme));
    }

    protected virtual async Task<IActionResult> SetSuccessResultAsync(OpenIddictRequest request, IdentityUser user)
    {
        var resetAccessFailedCountResult = await UserManager.ResetAccessFailedCountAsync(user);
        if (!resetAccessFailedCountResult.Succeeded)
        {
            return await RollbackAndCreateInvalidGrantResultAsync("Invalid username or password!");
        }

        // Clear the dynamic claims cache.
        await IdentityDynamicClaimsPrincipalContributorCache.ClearAsync(user.Id, user.TenantId);

        // Create a new ClaimsPrincipal containing the claims that
        // will be used to create an id_token, a token or a code.
        var principal = await SignInManager.CreateUserPrincipalAsync(user);

        var rememberMe = request.GetParameter("RememberMe").ToString();
        if (!rememberMe.IsNullOrWhiteSpace() && bool.TryParse(rememberMe, out var rememberMeValue) && rememberMeValue)
        {
            var claim = new Claim(AbpClaimTypes.RememberMe, true.ToString()).SetDestinations(OpenIddictConstants.Destinations.AccessToken);
            principal.Identities.FirstOrDefault()?.AddClaim(claim);
        }

        principal.SetScopes(request.GetScopes());
        principal.SetResources(await GetResourcesAsync(request.GetScopes()));

        await OpenIddictClaimsPrincipalManager.HandleAsync(request, principal);

        await IdentitySecurityLogManager.SaveAsync(
            new IdentitySecurityLogContext
            {
                Identity = OpenIddictSecurityLogIdentityConsts.OpenIddict,
                Action = OpenIddictSecurityLogActionConsts.LoginSucceeded,
                UserName = request.Username,
                ClientId = request.ClientId
            }
        );

        await UpdateUserLastSignInTimeAsync(user);

        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    protected virtual async Task<IActionResult> RollbackAndCreateInvalidGrantResultAsync(string errorDescription)
    {
        if (CurrentUnitOfWork != null)
        {
            await CurrentUnitOfWork.RollbackAsync();
        }

        var properties = new AuthenticationProperties(new Dictionary<string, string>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = errorDescription
        });

        return Forbid(properties, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    protected virtual async Task UpdateUserLastSignInTimeAsync(IdentityUser user)
    {
        await UserManager.UpdateLastSignInTimeAsync(user.Id);
    }

    protected virtual async Task<bool> IsTfaEnabledAsync(IdentityUser user)
    {
        return UserManager.SupportsUserTwoFactor &&
               await UserManager.GetTwoFactorEnabledAsync(user) &&
               (await UserManager.GetValidTwoFactorProvidersAsync(user)).Count > 0;
    }

    public enum ChangePasswordType
    {
        ShouldChangePasswordOnNextLogin,
        PeriodicallyChangePassword
    }
}
