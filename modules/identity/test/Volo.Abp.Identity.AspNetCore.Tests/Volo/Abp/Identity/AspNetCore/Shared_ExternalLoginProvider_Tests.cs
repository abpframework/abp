using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Identity.AspNetCore;

public class Shared_ExternalLoginProvider_Tests : AbpIdentityAspNetCoreTestBase
{
    private readonly Guid _tenantId = Guid.NewGuid();

    public Shared_ExternalLoginProvider_Tests()
    {
        GetRequiredService<IOptions<AbpMultiTenancyOptions>>().Value.UserSharingStrategy = TenantUserSharingStrategy.Shared;
    }

    [Fact]
    public async Task Should_Read_The_External_User_With_The_Settings_That_Authenticated_The_User()
    {
        using (GetRequiredService<ICurrentTenant>().Change(_tenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            var user = new IdentityUser(Guid.NewGuid(), "ext_user", "ext_user@test.com", _tenantId) { IsExternal = true };
            (await userManager.CreateAsync(user)).CheckErrors();
            (await userManager.AddLoginAsync(user, new UserLoginInfo(FakeExternalLoginProvider.Name, "123", FakeExternalLoginProvider.Name))).CheckErrors();
            await uow.CompleteAsync();
        }

        var result = await GetResponseAsStringAsync("api/signin-test/password?userName=ext_user&password=abc");

        result.ShouldBe("Succeeded");
        var calls = GetRequiredService<FakeExternalLoginProviderCalls>();
        calls.UserInfoRead.ShouldBeTrue();
        calls.UserInfoTenantId.ShouldBeNull();

        using (GetRequiredService<ICurrentTenant>().Change(_tenantId))
        using (GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var user = await GetRequiredService<IdentityUserManager>().FindByNameAsync("ext_user");
            user.Name.ShouldBe("Test Name");
            user.Surname.ShouldBe("Test Surname");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_Return_The_User_That_Is_Linked_To_The_Provider(bool lockedOut)
    {
        var suffix = Guid.NewGuid().ToString("N").Substring(0, 12);
        var linkedUserId = Guid.Parse("ffffffff-0000-0000-0000-" + suffix);
        var linkedTenantId = Guid.NewGuid();
        using (GetRequiredService<ICurrentTenant>().Change(linkedTenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var userManager = GetRequiredService<IdentityUserManager>();
            var user = new IdentityUser(linkedUserId, "ext_user", "ext_user@test.com", linkedTenantId) { IsExternal = true };
            (await userManager.CreateAsync(user)).CheckErrors();
            (await userManager.AddLoginAsync(user, new UserLoginInfo(FakeExternalLoginProvider.Name, "123", FakeExternalLoginProvider.Name))).CheckErrors();
            if (lockedOut)
            {
                (await userManager.SetLockoutEnabledAsync(user, true)).CheckErrors();
                (await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddDays(1))).CheckErrors();
            }

            await uow.CompleteAsync();
        }

        // The record of the same shared user in another tenant comes first and isn't linked to the provider.
        var otherTenantId = Guid.NewGuid();
        using (GetRequiredService<ICurrentTenant>().Change(otherTenantId))
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            await GetRequiredService<IIdentityUserRepository>().InsertAsync(
                new IdentityUser(Guid.Parse("00000000-0000-0000-0000-" + suffix), "ext_user", "ext_user@test.com", otherTenantId) { IsExternal = true });
            await uow.CompleteAsync();
        }

        var result = await GetResponseAsStringAsync("api/signin-test/password-external-user?userName=ext_user&password=abc");

        result.ShouldBe((lockedOut ? "LockedOut" : "Succeeded") + "|" + linkedUserId);
    }
}
