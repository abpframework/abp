using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;

namespace Volo.Abp.Identity.AspNetCore;

public class FakeExternalLoginProviderCalls : ISingletonDependency
{
    public bool UserInfoRead { get; set; }

    public Guid? UserInfoTenantId { get; set; }
}

public class FakeExternalLoginProvider : ExternalLoginProviderBase, ITransientDependency
{
    public const string Name = "Fake";

    private readonly FakeExternalLoginProviderCalls _calls;

    public FakeExternalLoginProvider(
        IGuidGenerator guidGenerator,
        ICurrentTenant currentTenant,
        IdentityUserManager userManager,
        IIdentityUserRepository identityUserRepository,
        IOptions<IdentityOptions> identityOptions,
        IOptions<AbpIdentityOptions> abpIdentityOptions,
        FakeExternalLoginProviderCalls calls)
        : base(
            guidGenerator,
            currentTenant,
            userManager,
            identityUserRepository,
            identityOptions,
            abpIdentityOptions)
    {
        _calls = calls;
    }

    public override Task<bool> TryAuthenticateAsync(string userName, string plainPassword)
    {
        return Task.FromResult(
            (userName == "ext_user" || userName == "ext_2fa_user") && plainPassword == "abc"
        );
    }

    public override Task<bool> IsEnabledAsync()
    {
        return Task.FromResult(true);
    }

    protected override Task<ExternalLoginUserInfo> GetUserInfoAsync(string userName)
    {
        _calls.UserInfoRead = true;
        _calls.UserInfoTenantId = CurrentTenant.Id;

        if (userName == "ext_2fa_user")
        {
            // TwoFactorEnabled is not set, so the two factor state of the user is left untouched.
            return Task.FromResult(
                new ExternalLoginUserInfo("ext_2fa_user@test.com")
                {
                    EmailConfirmed = true,
                    ProviderKey = "456"
                }
            );
        }

        if (userName != "ext_user")
        {
            throw new ArgumentException();
        }

        return Task.FromResult(
            new ExternalLoginUserInfo("ext_user@test.com")
            {
                Name = "Test Name", //optional, if the provider knows it
                    Surname = "Test Surname", //optional, if the provider knows it
                    EmailConfirmed = true, //optional, if the provider knows it
                    TwoFactorEnabled = false, //optional, if the provider knows it
                    PhoneNumber = "123", //optional, if the provider knows it
                    PhoneNumberConfirmed = false, //optional, if the provider knows it
                    ProviderKey = "123" //The id of the user on the provider side
                }
        );
    }
}
