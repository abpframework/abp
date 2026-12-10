using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace Volo.Abp.Identity;

// A help desk user manages customers without having the customer role, using the real permission checks.
public class IdentityUserAppService_DelegatedManagement_Tests : AbpIdentityApplicationTestBase
{
    private const string Password = "1q2w3E*_Initial";

    private readonly IIdentityUserAppService _userAppService;
    private readonly IIdentityUserRepository _userRepository;
    private readonly IdentityUserManager _userManager;
    private readonly IdentityRoleManager _roleManager;
    private readonly IPermissionManager _permissionManager;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;
    private readonly IdentityTestData _testData;

    public IdentityUserAppService_DelegatedManagement_Tests()
    {
        _userAppService = GetRequiredService<IIdentityUserAppService>();
        _userRepository = GetRequiredService<IIdentityUserRepository>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _roleManager = GetRequiredService<IdentityRoleManager>();
        _permissionManager = GetRequiredService<IPermissionManager>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _testData = GetRequiredService<IdentityTestData>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        // The test module allows everything; restore the real authorization services for these tests.
        services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
        services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
    }

    [Fact]
    public async Task HelpDesk_Should_Set_The_Password_Of_A_Customer()
    {
        var (helpDesk, customer) = await CreateHelpDeskAndCustomerAsync();

        using (ChangeTo(helpDesk))
        {
            await _userAppService.UpdateAsync(customer, await CreatePasswordUpdateAsync(customer));
        }

        await AssertPasswordAsync(customer, "1q2w3E*_Changed", true);
    }

    [Fact]
    public async Task HelpDesk_Should_Not_Set_The_Password_Of_A_Customer_With_An_Extra_Permission()
    {
        var (helpDesk, customer) = await CreateHelpDeskAndCustomerAsync();
        await _permissionManager.SetForUserAsync(customer, IdentityPermissions.Users.Delete, true);

        using (ChangeTo(helpDesk))
        {
            var exception = await Should.ThrowAsync<BusinessException>(async () =>
                await _userAppService.UpdateAsync(customer, await CreatePasswordUpdateAsync(customer)));
            exception.Code.ShouldBe(IdentityErrorCodes.CanNotManageUser);
        }

        await AssertPasswordAsync(customer, Password, true);
    }

    [Fact]
    public async Task HelpDesk_Should_Set_The_Password_Of_A_Customer_When_It_Has_The_Same_Extra_Permission()
    {
        var (helpDesk, customer) = await CreateHelpDeskAndCustomerAsync();
        await _permissionManager.SetForUserAsync(customer, IdentityPermissions.Users.Delete, true);
        await _permissionManager.SetForUserAsync(helpDesk, IdentityPermissions.Users.Delete, true);

        using (ChangeTo(helpDesk))
        {
            await _userAppService.UpdateAsync(customer, await CreatePasswordUpdateAsync(customer));
        }

        await AssertPasswordAsync(customer, "1q2w3E*_Changed", true);
    }

    [Fact]
    public async Task HelpDesk_Should_Not_Change_The_Account_Of_An_Admin()
    {
        var (helpDesk, _) = await CreateHelpDeskAndCustomerAsync();
        var admin = await _userRepository.GetAsync(_testData.UserAdminId);

        using (ChangeTo(helpDesk))
        {
            var exception = await Should.ThrowAsync<BusinessException>(async () =>
                await _userAppService.UpdateAsync(admin.Id, new IdentityUserUpdateDto
                {
                    UserName = admin.UserName,
                    Email = "taken@abp.io",
                    LockoutEnabled = admin.LockoutEnabled,
                    IsActive = admin.IsActive,
                    ConcurrencyStamp = admin.ConcurrencyStamp
                }));
            exception.Code.ShouldBe(IdentityErrorCodes.CanNotManageUser);
        }

        (await _userRepository.GetAsync(_testData.UserAdminId)).Email.ShouldBe(admin.Email);
    }

    private async Task<(Guid HelpDesk, Guid Customer)> CreateHelpDeskAndCustomerAsync()
    {
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            (await _roleManager.CreateAsync(new IdentityRole(Guid.NewGuid(), "helpdesk"))).CheckErrors();
            (await _roleManager.CreateAsync(new IdentityRole(Guid.NewGuid(), "customer"))).CheckErrors();

            var helpDesk = new IdentityUser(Guid.NewGuid(), "helpdesk-user", "helpdesk-user@abp.io");
            (await _userManager.CreateAsync(helpDesk, Password)).CheckErrors();
            (await _userManager.AddToRoleAsync(helpDesk, "helpdesk")).CheckErrors();

            var customer = new IdentityUser(Guid.NewGuid(), "customer-user", "customer-user@abp.io");
            (await _userManager.CreateAsync(customer, Password)).CheckErrors();
            (await _userManager.AddToRoleAsync(customer, "customer")).CheckErrors();

            await uow.CompleteAsync();

            foreach (var permission in new[] { IdentityPermissions.Users.Default, IdentityPermissions.Users.Update, IdentityPermissions.Roles.Default })
            {
                await _permissionManager.SetForRoleAsync("helpdesk", permission, true);
            }

            await _permissionManager.SetForRoleAsync("customer", IdentityPermissions.Roles.Default, true);

            return (helpDesk.Id, customer.Id);
        }
    }

    private async Task<IdentityUserUpdateDto> CreatePasswordUpdateAsync(Guid userId)
    {
        var user = await _userRepository.GetAsync(userId);
        return new IdentityUserUpdateDto
        {
            UserName = user.UserName,
            Email = user.Email,
            LockoutEnabled = user.LockoutEnabled,
            IsActive = user.IsActive,
            Password = "1q2w3E*_Changed",
            ConcurrencyStamp = user.ConcurrencyStamp
        };
    }

    private async Task AssertPasswordAsync(Guid userId, string password, bool expected)
    {
        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var user = await _userManager.GetByIdAsync(userId);
            (await _userManager.CheckPasswordAsync(user, password)).ShouldBe(expected);
            await uow.CompleteAsync();
        }
    }

    private IDisposable ChangeTo(Guid helpDeskUserId)
    {
        return _currentPrincipalAccessor.Change(new[]
        {
            new Claim(AbpClaimTypes.UserId, helpDeskUserId.ToString()),
            new Claim(AbpClaimTypes.Role, "helpdesk")
        });
    }
}
