using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using IdentityUser = Volo.Abp.Identity.IdentityUser;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.Account.Settings;
using Volo.Abp.Identity;
using Volo.Abp.Uow;
using Volo.Abp.Users;
using Xunit;

namespace Volo.Abp.Account;

public class ProfileAppService_ChangeEmail_Tests : ProfileAppService_ChangeEmail_TestBase
{
    [Fact]
    public async Task Should_Not_Change_The_Email_Without_The_Current_Password()
    {
        var user = await CreateUserAsync(Password);

        await Should.ThrowAsync<AbpIdentityResultException>(() => UpdateEmailAsync(user, currentPassword: null));
        await Should.ThrowAsync<AbpIdentityResultException>(() => UpdateEmailAsync(user, currentPassword: "Wrong1q2w3E*"));

        (await GetEmailAsync(user)).ShouldBe(user.Email);
    }

    [Fact]
    public async Task Should_Not_Change_Other_Fields_Without_The_Current_Password()
    {
        var user = await CreateUserAsync(Password);
        CurrentUserSubstitute.Id.Returns(user.Id);
        CurrentUserSubstitute.IsAuthenticated.Returns(true);

        using (GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false))
        {
            await Should.ThrowAsync<AbpIdentityResultException>(() => GetRequiredService<IProfileAppService>().UpdateAsync(new UpdateProfileDto
            {
                UserName = "renamed-" + user.UserName,
                Email = GetNewEmail(user)
            }));
        }

        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin();
        var reloaded = await GetRequiredService<IdentityUserManager>().GetByIdAsync(user.Id);
        reloaded.UserName.ShouldBe(user.UserName);
        reloaded.Email.ShouldBe(user.Email);
    }

    [Fact]
    public async Task Should_Change_The_Email_With_The_Current_Password()
    {
        var user = await CreateUserAsync(Password);

        var result = await UpdateEmailAsync(user, Password);

        result.Email.ShouldBe(GetNewEmail(user));
        (await GetEmailAsync(user)).ShouldBe(GetNewEmail(user));
    }

    [Fact]
    public async Task Should_Change_The_Email_Of_A_User_Without_Password()
    {
        var user = await CreateUserAsync(password: null);

        var result = await UpdateEmailAsync(user, currentPassword: null);

        result.Email.ShouldBe(GetNewEmail(user));
        (await GetEmailAsync(user)).ShouldBe(GetNewEmail(user));
    }

    [Fact]
    public async Task Should_Not_Ask_For_The_Password_When_The_Email_Is_Not_Changed()
    {
        var user = await CreateUserAsync(Password);
        CurrentUserSubstitute.Id.Returns(user.Id);
        CurrentUserSubstitute.IsAuthenticated.Returns(true);

        var result = await GetRequiredService<IProfileAppService>().UpdateAsync(new UpdateProfileDto
        {
            UserName = user.UserName,
            Email = user.Email.ToUpperInvariant(),
            Name = "New name"
        });

        result.Name.ShouldBe("New name");
        (await GetEmailAsync(user)).ShouldBe(user.Email);
    }
}

public class ProfileAppService_ChangeEmail_Without_Password_Requirement_Tests : ProfileAppService_ChangeEmail_TestBase
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        base.SetAbpApplicationCreationOptions(options);
        options.Services.ReplaceConfiguration(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["Settings:" + AccountSettingNames.RequirePasswordToChangeEmail] = "false"
            })
            .Build());
    }

    [Fact]
    public async Task Should_Change_The_Email_Without_The_Current_Password_When_It_Is_Not_Required()
    {
        var user = await CreateUserAsync(Password);

        var result = await UpdateEmailAsync(user, currentPassword: null);

        result.Email.ShouldBe(GetNewEmail(user));
        (await GetEmailAsync(user)).ShouldBe(GetNewEmail(user));
    }
}

public abstract class ProfileAppService_ChangeEmail_TestBase : AbpAccountApplicationTestBase
{
    protected const string Password = "1q2w3E*Pass";

    protected ICurrentUser CurrentUserSubstitute;

    protected override void AfterAddApplication(IServiceCollection services)
    {
        CurrentUserSubstitute = Substitute.For<ICurrentUser>();
        services.AddSingleton(CurrentUserSubstitute);
    }

    protected async Task<IdentityUser> CreateUserAsync(string password)
    {
        var userName = "change-email-" + Guid.NewGuid().ToString("N");
        var user = new IdentityUser(Guid.NewGuid(), userName, userName + "@abp.io");
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            (password == null ? await userManager.CreateAsync(user) : await userManager.CreateAsync(user, password)).CheckErrors();
            await uow.CompleteAsync();
        }

        return user;
    }

    protected Task<ProfileDto> UpdateEmailAsync(IdentityUser user, string currentPassword)
    {
        CurrentUserSubstitute.Id.Returns(user.Id);
        CurrentUserSubstitute.IsAuthenticated.Returns(true);

        return GetRequiredService<IProfileAppService>().UpdateAsync(new UpdateProfileDto
        {
            UserName = user.UserName,
            Email = GetNewEmail(user),
            CurrentPassword = currentPassword
        });
    }

    protected static string GetNewEmail(IdentityUser user)
    {
        return "new-" + user.UserName + "@abp.io";
    }

    protected async Task<string> GetEmailAsync(IdentityUser user)
    {
        using var uow = GetRequiredService<IUnitOfWorkManager>().Begin();
        return (await GetRequiredService<IdentityUserManager>().GetByIdAsync(user.Id)).Email;
    }
}
