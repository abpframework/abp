using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Volo.Abp.IdentityServer.AspNetIdentity;

public class AbpResourceOwnerPasswordValidatorExternalLoginWithPassword_Tests : AbpResourceOwnerPasswordValidatorTestBase
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Configure<AbpIdentityOptions>(options =>
        {
            options.ExternalLoginProviders.Add<TestExternalLoginProviderWithPassword>(TestExternalLoginProviderWithPassword.Name);
        });
        services.AddTransient<TestExternalLoginProviderWithPassword>();
        services.AddSingleton<TestExternalLoginProviderWithPasswordCalls>();
    }

    [Fact]
    public async Task External_Login_Should_Update_A_Linked_User_With_The_Password()
    {
        await CreateUserAsync(twoFactorEnabled: false, linkedExternalLoginProvider: TestExternalLoginProviderWithPassword.Name);
        var context = CreateContext(password: TestExternalLoginProviderWithPassword.Password);

        await ValidateAsync(context);

        context.Result.IsError.ShouldBeFalse();
        GetRequiredService<TestExternalLoginProviderWithPasswordCalls>().UpdatedWithPassword.ShouldBe(TestExternalLoginProviderWithPassword.Password);
    }

    [Fact]
    public async Task External_Login_Should_Create_A_User_With_The_Password()
    {
        var context = CreateContext(password: TestExternalLoginProviderWithPassword.Password);

        await ValidateAsync(context);

        context.Result.IsError.ShouldBeFalse();
        GetRequiredService<TestExternalLoginProviderWithPasswordCalls>().CreatedWithPassword.ShouldBe(TestExternalLoginProviderWithPassword.Password);
    }
}

public class TestExternalLoginProviderWithPassword : IExternalLoginProvider, IExternalLoginProviderWithPassword
{
    public const string Name = "TestWithPassword";
    public const string Password = "external-with-password-1q2w3E*";

    private readonly IdentityUserManager _userManager;
    private readonly TestExternalLoginProviderWithPasswordCalls _calls;

    public TestExternalLoginProviderWithPassword(IdentityUserManager userManager, TestExternalLoginProviderWithPasswordCalls calls)
    {
        _userManager = userManager;
        _calls = calls;
    }

    public bool CanObtainUserInfoWithoutPassword => false;

    public Task<bool> TryAuthenticateAsync(string userName, string plainPassword)
    {
        return Task.FromResult(plainPassword == Password);
    }

    public Task<bool> IsEnabledAsync()
    {
        return Task.FromResult(true);
    }

    public Task<IdentityUser> CreateUserAsync(string userName, string providerName)
    {
        throw new NotImplementedException();
    }

    public Task UpdateUserAsync(IdentityUser user, string providerName)
    {
        throw new NotImplementedException();
    }

    public async Task<IdentityUser> CreateUserAsync(string userName, string providerName, string plainPassword)
    {
        _calls.CreatedWithPassword = plainPassword;
        var user = new IdentityUser(Guid.NewGuid(), userName, userName + "@abp.io") { IsExternal = true };
        (await _userManager.CreateAsync(user)).CheckErrors();
        (await _userManager.AddLoginAsync(user, new UserLoginInfo(providerName, userName, providerName))).CheckErrors();
        return user;
    }

    public Task UpdateUserAsync(IdentityUser user, string providerName, string plainPassword)
    {
        _calls.UpdatedWithPassword = plainPassword;
        return Task.CompletedTask;
    }
}

public class TestExternalLoginProviderWithPasswordCalls
{
    public string CreatedWithPassword { get; set; }

    public string UpdatedWithPassword { get; set; }
}
