using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Volo.Abp.Account.Settings;
using Volo.Abp.AspNetCore.Components.Messages;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Settings;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Settings;

namespace Volo.Abp.Account.Blazor.Pages.Account;

public partial class AccountManage
{
    [Parameter]
    public string? Culture { get; set; }

    [Inject] protected IProfileAppService ProfileAppService { get; set; }

    [Inject] protected IUiMessageService UiMessageService { get; set; }

    [Inject] protected ISettingProvider SettingProvider { get; set; }

    protected string SelectedTab = "Password";

    protected ChangePasswordModel ChangePasswordModel;

    protected PersonalInfoModel PersonalInfoModel;

    protected string OriginalEmail;

    protected bool IsPasswordRequiredToChangeEmail;

    protected bool ShowCurrentPasswordToChangeEmail => IsPasswordRequiredToChangeEmail && ChangePasswordModel is { HideOldPasswordInput: false } &&
        !string.Equals(PersonalInfoModel.Email, OriginalEmail, StringComparison.InvariantCultureIgnoreCase);

    protected override async Task OnInitializedAsync()
    {
        await GetUserInformations();
    }

    protected async Task GetUserInformations()
    {
        var user = await ProfileAppService.GetAsync();

        ChangePasswordModel = new ChangePasswordModel
        {
            HideOldPasswordInput = !user.HasPassword
        };

        PersonalInfoModel = ObjectMapper.Map<ProfileDto, PersonalInfoModel>(user);
        OriginalEmail = user.Email;
        IsPasswordRequiredToChangeEmail =
            await SettingProvider.IsTrueAsync(IdentitySettingNames.User.IsEmailUpdateEnabled) &&
            await SettingProvider.IsTrueAsync(AccountSettingNames.RequirePasswordToChangeEmail);
    }

    protected async Task ChangePasswordAsync()
    {
        if (!ChangePasswordModel.HideOldPasswordInput && string.IsNullOrWhiteSpace(ChangePasswordModel.CurrentPassword))
        {
            return;
        }

        if (ChangePasswordModel.NewPassword != ChangePasswordModel.NewPasswordConfirm)
        {
            await UiMessageService.Warn(L["NewPasswordConfirmFailed"]);
            return;
        }

        if (ChangePasswordModel.CurrentPassword == ChangePasswordModel.NewPassword) 
        {
            await UiMessageService.Warn(L["NewPasswordSameAsOld"]);
            return;
        }

        await ProfileAppService.ChangePasswordAsync(new ChangePasswordInput
        {
            CurrentPassword = ChangePasswordModel.CurrentPassword,
            NewPassword = ChangePasswordModel.NewPassword
        });

        // The password change updates the user, so reload the profile to get its new concurrency stamp and password state.
        await GetUserInformations();

        ChangePasswordModel.Clear();

        await UiMessageService.Success(L["PasswordChanged"]);
    }

    protected virtual async Task UpdatePersonalInfoAsync()
    {
        try
        {
            var input = ObjectMapper.Map<PersonalInfoModel, UpdateProfileDto>(PersonalInfoModel);
            if (!ShowCurrentPasswordToChangeEmail)
            {
                input.CurrentPassword = null;
            }

            var profile = await ProfileAppService.UpdateAsync(input);

            PersonalInfoModel.Email = profile.Email;
            PersonalInfoModel.ConcurrencyStamp = profile.ConcurrencyStamp;
            OriginalEmail = profile.Email;
            PersonalInfoModel.CurrentPassword = null;

            await UiMessageService.Success(L["PersonalSettingsSaved"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}

public class ChangePasswordModel
{
    public string CurrentPassword { get; set; }

    public string NewPassword { get; set; }

    public string NewPasswordConfirm { get; set; }

    public bool HideOldPasswordInput { get; set; }

    public void Clear()
    {
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        NewPasswordConfirm = string.Empty;
    }
}

public class PersonalInfoModel : ExtensibleObject
{
    public string UserName { get; set; }

    public string Email { get; set; }

    public string Name { get; set; }

    public string Surname { get; set; }

    public string PhoneNumber { get; set; }

    public bool PhoneNumberConfirmed { get; set; }

    public bool EmailConfirmed { get; set; }

    public string ConcurrencyStamp { get; set; }

    public string CurrentPassword { get; set; }
}
