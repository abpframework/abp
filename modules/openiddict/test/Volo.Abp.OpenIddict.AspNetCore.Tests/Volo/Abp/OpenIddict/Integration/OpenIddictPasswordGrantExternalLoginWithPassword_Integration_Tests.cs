using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.MultiTenancy;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Volo.Abp.OpenIddict.Integration;

public class OpenIddictPasswordGrantExternalLoginWithPassword_Integration_Tests : OpenIddictPasswordGrantIntegrationTestBase
{
    protected override void ConfigureServices(IServiceCollection services)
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
        await WithUnitOfWorkAsync(async serviceProvider =>
        {
            var userManager = serviceProvider.GetRequiredService<IdentityUserManager>();
            var user = await userManager.FindByNameAsync(OpenIddictPasswordGrantTestData.UserName);
            (await userManager.SetTwoFactorEnabledAsync(user, false)).CheckErrors();
            (await userManager.AddLoginAsync(user, new UserLoginInfo(TestExternalLoginProviderWithPassword.Name, user.UserName, TestExternalLoginProviderWithPassword.Name))).CheckErrors();
        });

        var response = await RequestPasswordTokenAsync(password: TestExternalLoginProviderWithPassword.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("access_token").GetString().ShouldNotBeNullOrWhiteSpace();
        GetRequiredService<TestExternalLoginProviderWithPasswordCalls>().UpdatedWithPassword.ShouldBe(TestExternalLoginProviderWithPassword.Password);
    }

    [Fact]
    public async Task External_Login_Should_Update_A_Shared_Tenant_User_With_The_Settings_That_Authenticated_The_User()
    {
        GetRequiredService<IOptions<AbpMultiTenancyOptions>>().Value.UserSharingStrategy = TenantUserSharingStrategy.Shared;
        var tenantId = Guid.NewGuid();
        using (GetRequiredService<ICurrentTenant>().Change(tenantId))
        {
            await WithUnitOfWorkAsync(async serviceProvider =>
            {
                var userManager = serviceProvider.GetRequiredService<IdentityUserManager>();
                var user = new IdentityUser(Guid.NewGuid(), TestExternalLoginProviderWithPassword.NewUserName, TestExternalLoginProviderWithPassword.NewUserName + "@abp.io", tenantId) { IsExternal = true };
                (await userManager.CreateAsync(user)).CheckErrors();
                (await userManager.AddLoginAsync(user, new UserLoginInfo(TestExternalLoginProviderWithPassword.Name, user.UserName, TestExternalLoginProviderWithPassword.Name))).CheckErrors();
            });
        }

        var response = await RequestPasswordTokenAsync(
            new Dictionary<string, string> { ["username"] = TestExternalLoginProviderWithPassword.NewUserName },
            TestExternalLoginProviderWithPassword.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var calls = GetRequiredService<TestExternalLoginProviderWithPasswordCalls>();
        calls.UpdatedWithPassword.ShouldBe(TestExternalLoginProviderWithPassword.Password);
        calls.UpdatedTenantId.ShouldBeNull();
    }

    [Fact]
    public async Task External_Login_Should_Create_A_User_With_The_Password()
    {
        var response = await RequestPasswordTokenAsync(
            new Dictionary<string, string> { ["username"] = TestExternalLoginProviderWithPassword.NewUserName },
            TestExternalLoginProviderWithPassword.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        GetRequiredService<TestExternalLoginProviderWithPasswordCalls>().CreatedWithPassword.ShouldBe(TestExternalLoginProviderWithPassword.Password);
        await WithUnitOfWorkAsync(async serviceProvider =>
        {
            var user = await serviceProvider.GetRequiredService<IdentityUserManager>().FindByNameAsync(TestExternalLoginProviderWithPassword.NewUserName);
            user.ShouldNotBeNull();
            user.IsExternal.ShouldBeTrue();
        });
    }
}

public class TestExternalLoginProviderWithPassword : IExternalLoginProvider, IExternalLoginProviderWithPassword
{
    public const string Name = "TestWithPassword";
    public const string Password = "external-with-password-1q2w3E*";
    public const string NewUserName = "new-external-user";

    private readonly IdentityUserManager _userManager;
    private readonly ICurrentTenant _currentTenant;
    private readonly TestExternalLoginProviderWithPasswordCalls _calls;

    public TestExternalLoginProviderWithPassword(IdentityUserManager userManager, ICurrentTenant currentTenant, TestExternalLoginProviderWithPasswordCalls calls)
    {
        _userManager = userManager;
        _currentTenant = currentTenant;
        _calls = calls;
    }

    public bool CanObtainUserInfoWithoutPassword => false;

    public Task<bool> TryAuthenticateAsync(string userName, string plainPassword)
    {
        return Task.FromResult((userName == OpenIddictPasswordGrantTestData.UserName || userName == NewUserName) && plainPassword == Password);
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
        _calls.UpdatedTenantId = _currentTenant.Id;
        return Task.CompletedTask;
    }
}

public class TestExternalLoginProviderWithPasswordCalls
{
    public string CreatedWithPassword { get; set; }

    public string UpdatedWithPassword { get; set; }

    public Guid? UpdatedTenantId { get; set; }
}
