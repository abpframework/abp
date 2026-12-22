using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Identity;
using Volo.Abp.Identity.Localization;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Account.Web.Pages.Account;

public class ResetPassword_Tests : AbpAccountWebTestBase
{
    private const string NewPassword = "N3wP@ssW0rd";

    [Fact]
    public async Task Should_Reset_The_Password_Of_External_User_By_Default()
    {
        var (userId, resetToken) = await CreateExternalUserAsync();

        var (result, _, _, _) = await ResetPasswordAsync(userId, resetToken);

        result.ShouldBeOfType<RedirectToPageResult>().PageName.ShouldBe("./ResetPasswordConfirmation");
        (await CheckPasswordAsync(userId, NewPassword)).ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Show_A_Warning_When_Password_Reset_Is_Disabled_For_External_Users()
    {
        GetRequiredService<IOptions<AbpIdentityOptions>>().Value.DisablePasswordResetForExternalUsers = true;
        var (userId, resetToken) = await CreateExternalUserAsync();

        var (result, alerts, resetNotAllowed, invalidToken) = await ResetPasswordAsync(userId, resetToken);

        result.ShouldBeOfType<PageResult>();
        alerts.ShouldContain(GetRequiredService<IStringLocalizer<IdentityResource>>()[IdentityErrorCodes.ExternalUserPasswordChange].Value);
        resetNotAllowed.ShouldBeTrue();
        invalidToken.ShouldBeFalse();
        (await CheckPasswordAsync(userId, NewPassword)).ShouldBeFalse();
    }

    [Fact]
    public async Task ForgotPassword_Should_Show_A_Message_When_Password_Reset_Is_Disabled_For_External_Users()
    {
        GetRequiredService<IOptions<AbpIdentityOptions>>().Value.DisablePasswordResetForExternalUsers = true;
        var (userId, _) = await CreateExternalUserAsync();
        string email;
        using (GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            email = (await GetRequiredService<IdentityUserManager>().GetByIdAsync(userId)).Email;
        }

        using var scope = ServiceProvider.CreateScope();
        var page = CreatePage<ForgotPasswordModel>(scope.ServiceProvider);
        page.Email = email;

        IActionResult result;
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false))
        {
            result = await page.OnPostAsync();
            await uow.CompleteAsync();
        }

        result.ShouldBeOfType<PageResult>();
        GetAlerts(scope.ServiceProvider).ShouldContain(GetRequiredService<IStringLocalizer<IdentityResource>>()[IdentityErrorCodes.ExternalUserPasswordChange].Value);
    }

    private async Task<(Guid UserId, string ResetToken)> CreateExternalUserAsync()
    {
        var user = await CreateUserAsync();
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            var storedUser = await userManager.GetByIdAsync(user.Id);
            storedUser.IsExternal = true;
            (await userManager.UpdateAsync(storedUser)).Succeeded.ShouldBeTrue();
            var resetToken = await userManager.GeneratePasswordResetTokenAsync(storedUser);
            await uow.CompleteAsync();
            return (user.Id, resetToken);
        }
    }

    private async Task<(IActionResult Result, string[] Alerts, bool PasswordResetNotAllowed, bool InvalidToken)> ResetPasswordAsync(Guid userId, string resetToken)
    {
        using var scope = ServiceProvider.CreateScope();
        var page = CreatePage<ResetPasswordModel>(scope.ServiceProvider);
        page.UserId = userId;
        page.ResetToken = resetToken;
        page.Password = NewPassword;
        page.ConfirmPassword = NewPassword;

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false))
        {
            var result = await page.OnPostAsync();
            await uow.CompleteAsync();
            return (result, GetAlerts(scope.ServiceProvider), page.PasswordResetNotAllowed, page.InvalidToken);
        }
    }

    private async Task<bool> CheckPasswordAsync(Guid userId, string password)
    {
        using (GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            return await userManager.CheckPasswordAsync(await userManager.GetByIdAsync(userId), password);
        }
    }
}
