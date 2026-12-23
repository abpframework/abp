using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Identity;
using Volo.Abp.Uow;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Volo.Abp.Account;

public class AccountAppService_Tests : AbpAccountApplicationTestBase
{
    private readonly IAccountAppService _accountAppService;
    private readonly IIdentityUserRepository _identityUserRepository;
    private readonly ILookupNormalizer _lookupNormalizer;
    private readonly IdentityUserManager _userManager;
    private readonly IOptions<IdentityOptions> _identityOptions;

    public AccountAppService_Tests()
    {
        _accountAppService = GetRequiredService<IAccountAppService>();
        _identityUserRepository = GetRequiredService<IIdentityUserRepository>();
        _lookupNormalizer = GetRequiredService<ILookupNormalizer>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _identityOptions = GetRequiredService<IOptions<IdentityOptions>>();
    }

    [Fact]
    public async Task RegisterAsync()
    {
        await _identityOptions.SetAsync();

        var registerDto = new RegisterDto
        {
            UserName = "bob.lee",
            EmailAddress = "bob.lee@abp.io",
            Password = "P@ssW0rd",
            AppName = "MVC"
        };

        await _accountAppService.RegisterAsync(registerDto);

        var user = await _identityUserRepository.FindByNormalizedUserNameAsync(
            _lookupNormalizer.NormalizeName("bob.lee"));

        user.ShouldNotBeNull();
        user.UserName.ShouldBe("bob.lee");
        user.Email.ShouldBe("bob.lee@abp.io");

        (await _userManager.CheckPasswordAsync(user, "P@ssW0rd")).ShouldBeTrue();
    }

    [Fact]
    public async Task ResetPasswordAsync_Should_Reset_The_Password_Of_External_User_By_Default()
    {
        var (user, resetToken) = await CreateExternalUserAsync();

        (await _accountAppService.VerifyPasswordResetTokenAsync(new VerifyPasswordResetTokenInput { UserId = user.Id, ResetToken = resetToken })).ShouldBeTrue();
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false))
        {
            await _accountAppService.ResetPasswordAsync(new ResetPasswordDto { UserId = user.Id, ResetToken = resetToken, Password = "N3wP@ssW0rd" });
            await uow.CompleteAsync();
        }

        (await CheckPasswordAsync(user.Id, "N3wP@ssW0rd")).ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Reset_The_Password_Of_External_User_When_It_Is_Disabled()
    {
        GetRequiredService<IOptions<AbpIdentityOptions>>().Value.DisablePasswordResetForExternalUsers = true;
        var (user, resetToken) = await CreateExternalUserAsync();

        (await _accountAppService.VerifyPasswordResetTokenAsync(new VerifyPasswordResetTokenInput { UserId = user.Id, ResetToken = resetToken })).ShouldBeFalse();
        (await Should.ThrowAsync<BusinessException>(() => _accountAppService.SendPasswordResetCodeAsync(
            new SendPasswordResetCodeDto { Email = user.Email, AppName = "MVC" }))).Code.ShouldBe(IdentityErrorCodes.ExternalUserPasswordChange);
        (await Should.ThrowAsync<BusinessException>(() => _accountAppService.ResetPasswordAsync(
            new ResetPasswordDto { UserId = user.Id, ResetToken = resetToken, Password = "N3wP@ssW0rd" }))).Code.ShouldBe(IdentityErrorCodes.ExternalUserPasswordChange);

        (await CheckPasswordAsync(user.Id, "P@ssW0rd")).ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ResetPasswordAsync_For_External_User_Without_Password(bool disablePasswordReset, bool expectedHasPassword)
    {
        GetRequiredService<IOptions<AbpIdentityOptions>>().Value.DisablePasswordResetForExternalUsers = disablePasswordReset;
        var (user, resetToken) = await CreateExternalUserAsync(password: null);

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(isTransactional: false))
        {
            if (disablePasswordReset)
            {
                await Should.ThrowAsync<BusinessException>(() => _accountAppService.ResetPasswordAsync(
                    new ResetPasswordDto { UserId = user.Id, ResetToken = resetToken, Password = "N3wP@ssW0rd" }));
            }
            else
            {
                await _accountAppService.ResetPasswordAsync(new ResetPasswordDto { UserId = user.Id, ResetToken = resetToken, Password = "N3wP@ssW0rd" });
            }

            await uow.CompleteAsync();
        }

        using (GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            (await _userManager.HasPasswordAsync(await _userManager.GetByIdAsync(user.Id))).ShouldBe(expectedHasPassword);
        }
    }

    private async Task<(IdentityUser User, string ResetToken)> CreateExternalUserAsync(string password = "P@ssW0rd")
    {
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            await _identityOptions.SetAsync();
            var user = new IdentityUser(Guid.NewGuid(), "external.user", "external.user@abp.io");
            user.IsExternal = true;
            (password == null ? await _userManager.CreateAsync(user) : await _userManager.CreateAsync(user, password)).CheckErrors();
            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            await uow.CompleteAsync();
            return (user, resetToken);
        }
    }

    private async Task<bool> CheckPasswordAsync(Guid userId, string password)
    {
        using (GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            return await _userManager.CheckPasswordAsync(await _userManager.GetByIdAsync(userId), password);
        }
    }
}
