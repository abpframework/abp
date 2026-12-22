using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Identity;
using Volo.Abp.Uow;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Volo.Abp.Account.Web.Pages.Account;

// The external login is not linked to a user yet, the user is found by the email of the external login.
public class Login_ExternalLoginCallback_Tests : AbpAccountWebTestBase
{
    [Fact]
    public async Task Should_Sign_In_User_That_Is_Found_By_Email()
    {
        var user = await CreateUserAsync();
        var providerKey = Guid.NewGuid().ToString("N");

        await CallbackAsync(user, providerKey);

        IsSignedIn().ShouldBeTrue();
        (await FindByLoginAsync(providerKey)).ShouldNotBeNull().Id.ShouldBe(user.Id);
    }

    [Theory]
    [InlineData(RestrictedUserState.Inactive)]
    [InlineData(RestrictedUserState.LockedOut)]
    [InlineData(RestrictedUserState.RequiresConfirmation)]
    [InlineData(RestrictedUserState.MustChangePassword)]
    [InlineData(RestrictedUserState.PasswordExpired)]
    public async Task Should_Not_Sign_In_Restricted_User_That_Is_Found_By_Email(RestrictedUserState state)
    {
        var user = await CreateUserAsync(states: state);
        var providerKey = Guid.NewGuid().ToString("N");

        var (result, alerts) = await CallbackAsync(user, providerKey);

        result.ShouldBeOfType<PageResult>();
        alerts.ShouldBe(new[] { L(state == RestrictedUserState.LockedOut ? "UserLockedOutMessage" : "LoginIsNotAllowed") });
        IsSignedIn().ShouldBeFalse();
        (await FindByLoginAsync(providerKey)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Not_Link_External_Login_To_User_With_Unconfirmed_Email_And_Password()
    {
        var user = await CreateUnconfirmedUserAsync();
        var providerKey = Guid.NewGuid().ToString("N");

        var (result, alerts) = await CallbackAsync(user, providerKey);

        result.ShouldBeOfType<PageResult>();
        alerts.ShouldBe(new[] { L("LoginIsNotAllowed") });
        IsSignedIn().ShouldBeFalse();
        (await FindByLoginAsync(providerKey)).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Link_External_Login_To_User_With_Unconfirmed_Email_When_It_Is_Allowed()
    {
        GetRequiredService<IOptions<AbpAccountOptions>>().Value.LinkExternalLoginsToUnconfirmedUsersByEmail = true;
        var user = await CreateUnconfirmedUserAsync();
        var providerKey = Guid.NewGuid().ToString("N");

        await CallbackAsync(user, providerKey);

        IsSignedIn().ShouldBeTrue();
        (await FindByLoginAsync(providerKey)).ShouldNotBeNull().Id.ShouldBe(user.Id);
    }

    private async Task<IdentityUser> CreateUnconfirmedUserAsync()
    {
        var user = await CreateUserAsync();
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            var storedUser = await userManager.GetByIdAsync(user.Id);
            storedUser.SetEmailConfirmed(false);
            (await userManager.UpdateAsync(storedUser)).Succeeded.ShouldBeTrue();
            await uow.CompleteAsync();
            return storedUser;
        }
    }

    private async Task<(IActionResult Result, string[] Alerts)> CallbackAsync(IdentityUser user, string providerKey)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, providerKey),
            new Claim(ClaimTypes.Email, user.Email)
        }, IdentityConstants.ExternalScheme));

        using var scope = ServiceProvider.CreateScope();
        var page = CreatePage<LoginModel>(scope.ServiceProvider, principal);
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var result = await page.OnGetExternalLoginCallbackAsync("/");
            await uow.CompleteAsync();
            return (result, GetAlerts(scope.ServiceProvider));
        }
    }

    private async Task<IdentityUser> FindByLoginAsync(string providerKey)
    {
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            return await GetRequiredService<IdentityUserManager>().FindByLoginAsync(ExternalLoginProvider, providerKey);
        }
    }
}

public class Login_ExternalLoginCallback_ReplacedSignInManager_Tests : Login_ExternalLoginCallback_Tests
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        ReplaceSignInManager(services);
    }
}
