using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Account.Settings;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Settings;
using Volo.Abp.Settings;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Users;

namespace Volo.Abp.Account;

[Authorize]
public class ProfileAppService : IdentityAppServiceBase, IProfileAppService
{
    protected IdentityUserManager UserManager { get; }
    protected IOptions<IdentityOptions> IdentityOptions { get; }

    public ProfileAppService(
        IdentityUserManager userManager,
        IOptions<IdentityOptions> identityOptions)
    {
        UserManager = userManager;
        IdentityOptions = identityOptions;
    }

    public virtual async Task<ProfileDto> GetAsync()
    {
        var currentUser = await UserManager.GetByIdAsync(CurrentUser.GetId());

        return ObjectMapper.Map<IdentityUser, ProfileDto>(currentUser);
    }

    public virtual async Task<ProfileDto> UpdateAsync(UpdateProfileDto input)
    {
        await IdentityOptions.SetAsync();

        var user = await UserManager.GetByIdAsync(CurrentUser.GetId());

        user.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        var isEmailChanged = !string.Equals(user.Email, input.Email, StringComparison.InvariantCultureIgnoreCase) &&
                             await SettingProvider.IsTrueAsync(IdentitySettingNames.User.IsEmailUpdateEnabled);
        if (isEmailChanged)
        {
            await CheckCurrentPasswordToChangeEmailAsync(user, input.CurrentPassword);
        }

        if (!string.Equals(user.UserName, input.UserName, StringComparison.InvariantCultureIgnoreCase))
        {
            if (await SettingProvider.IsTrueAsync(IdentitySettingNames.User.IsUserNameUpdateEnabled))
            {
                (await UserManager.SetUserNameAsync(user, input.UserName)).CheckErrors();
            }
        }

        if (isEmailChanged)
        {
            (await UserManager.SetEmailAsync(user, input.Email)).CheckErrors();
        }

        if (user.PhoneNumber.IsNullOrWhiteSpace() && input.PhoneNumber.IsNullOrWhiteSpace())
        {
            input.PhoneNumber = user.PhoneNumber;
        }

        if (!string.Equals(user.PhoneNumber, input.PhoneNumber, StringComparison.InvariantCultureIgnoreCase))
        {
            (await UserManager.SetPhoneNumberAsync(user, input.PhoneNumber)).CheckErrors();
        }

        user.Name = input.Name?.Trim();
        user.Surname = input.Surname?.Trim();

        input.MapExtraPropertiesTo(user);

        (await UserManager.UpdateAsync(user)).CheckErrors();

        await CurrentUnitOfWork.SaveChangesAsync();

        return ObjectMapper.Map<IdentityUser, ProfileDto>(user);
    }

    protected virtual async Task CheckCurrentPasswordToChangeEmailAsync(IdentityUser user, string currentPassword)
    {
        // Like changing the password, changing the email asks for the current password.
        // Users without a password, like the users of external logins, are not asked for it.
        if (user.PasswordHash == null || !await SettingProvider.IsTrueAsync(AccountSettingNames.RequirePasswordToChangeEmail))
        {
            return;
        }

        if (currentPassword.IsNullOrEmpty() || !await UserManager.CheckPasswordAsync(user, currentPassword))
        {
            throw new AbpIdentityResultException(IdentityResult.Failed(UserManager.ErrorDescriber.PasswordMismatch()));
        }
    }

    public virtual async Task ChangePasswordAsync(ChangePasswordInput input)
    {
        await IdentityOptions.SetAsync();

        var currentUser = await UserManager.GetByIdAsync(CurrentUser.GetId());

        if (currentUser.IsExternal)
        {
            throw new BusinessException(code: IdentityErrorCodes.ExternalUserPasswordChange);
        }

        if (currentUser.PasswordHash == null)
        {
            (await UserManager.AddPasswordAsync(currentUser, input.NewPassword)).CheckErrors();

            return;
        }

        (await UserManager.ChangePasswordAsync(currentUser, input.CurrentPassword, input.NewPassword)).CheckErrors();
    }
}
