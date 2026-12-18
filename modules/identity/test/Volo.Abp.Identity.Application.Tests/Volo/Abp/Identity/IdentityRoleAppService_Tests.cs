using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Xunit;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.PermissionManagement;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.Security.Claims;

namespace Volo.Abp.Identity;

public class IdentityRoleAppService_Tests : AbpIdentityApplicationTestBase
{
    private readonly IIdentityRoleAppService _roleAppService;
    private readonly IIdentityRoleRepository _roleRepository;
    private readonly IPermissionManager _permissionManager;
    private readonly RolePermissionManagementProvider _rolePermissionManagementProvider;
    private readonly IdentityTestData _testData;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;
    public IdentityRoleAppService_Tests()
    {
        _testData = GetRequiredService<IdentityTestData>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _roleAppService = GetRequiredService<IIdentityRoleAppService>();
        _roleRepository = GetRequiredService<IIdentityRoleRepository>();
        _permissionManager = GetRequiredService<IPermissionManager>();
        _rolePermissionManagementProvider = GetRequiredService<RolePermissionManagementProvider>();
    }

    [Fact]
    public async Task GetAsync()
    {
        //Arrange

        var moderator = await GetRoleAsync("moderator");

        //Act

        var result = await _roleAppService.GetAsync(moderator.Id);

        //Assert

        result.Id.ShouldBe(moderator.Id);
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Change_Default_Of_Role_Operator_Does_Not_Have()
    {
        var adminRole = await GetRoleAsync("admin");

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _roleAppService.UpdateAsync(adminRole.Id, new IdentityRoleUpdateDto
                {
                    Name = adminRole.Name,
                    IsDefault = true,
                    IsPublic = adminRole.IsPublic,
                    ConcurrencyStamp = adminRole.ConcurrencyStamp
                });
            });

            exception.Code.ShouldBe(IdentityErrorCodes.CanNotChangeDefaultOfRoleYouDoNotHave);
        }

        (await _roleRepository.GetAsync(adminRole.Id)).IsDefault.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Default_Of_Role_Operator_Has()
    {
        var supporter = await _roleRepository.GetAsync(_testData.RoleSupporterId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _roleAppService.UpdateAsync(supporter.Id, new IdentityRoleUpdateDto
            {
                Name = supporter.Name,
                IsDefault = true,
                IsPublic = supporter.IsPublic,
                ConcurrencyStamp = supporter.ConcurrencyStamp
            });
        }

        (await _roleRepository.GetAsync(supporter.Id)).IsDefault.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_Other_Fields_Of_Role_Operator_Does_Not_Have()
    {
        var sale = await _roleRepository.GetAsync(_testData.RoleSaleId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _roleAppService.UpdateAsync(sale.Id, new IdentityRoleUpdateDto
            {
                Name = sale.Name,
                IsDefault = sale.IsDefault,
                IsPublic = !sale.IsPublic,
                ConcurrencyStamp = sale.ConcurrencyStamp
            });
        }

        (await _roleRepository.GetAsync(sale.Id)).IsPublic.ShouldBe(!sale.IsPublic);
    }

    [Fact]
    public async Task UpdateAsync_Should_Throw_When_Changing_Default_Without_Current_User()
    {
        var supporter = await _roleRepository.GetAsync(_testData.RoleSupporterId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.ClientId, "test-client")))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _roleAppService.UpdateAsync(supporter.Id, new IdentityRoleUpdateDto
                {
                    Name = supporter.Name,
                    IsDefault = true,
                    IsPublic = supporter.IsPublic,
                    ConcurrencyStamp = supporter.ConcurrencyStamp
                });
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }
    }

    [Fact]
    public async Task GetAllListAsync()
    {
        //Act

        var result = await _roleAppService.GetAllListAsync();

        //Assert

        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task GetListAsync()
    {
        //Act

        var result = await _roleAppService.GetListAsync(new GetIdentityRolesInput());

        //Assert

        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CreateAsync()
    {
        //Arrange

        var input = new IdentityRoleCreateDto
        {
            Name = Guid.NewGuid().ToString("N").Left(8)
        };

        //Act

        var result = await _roleAppService.CreateAsync(input);

        //Assert

        result.Id.ShouldNotBe(Guid.Empty);
        result.Name.ShouldBe(input.Name);

        var role = await _roleRepository.GetAsync(result.Id);
        role.Name.ShouldBe(input.Name);
    }

    [Fact]
    public async Task UpdateAsync()
    {
        //Arrange

        var moderator = await GetRoleAsync("moderator");

        var input = new IdentityRoleUpdateDto
        {
            Name = Guid.NewGuid().ToString("N").Left(8),
            ConcurrencyStamp = moderator.ConcurrencyStamp,
            IsDefault = moderator.IsDefault,
            IsPublic = moderator.IsPublic
        };

        //Act

        var result = await _roleAppService.UpdateAsync(moderator.Id, input);

        //Assert

        result.Id.ShouldBe(moderator.Id);
        result.Name.ShouldBe(input.Name);

        var updatedRole = await _roleRepository.GetAsync(moderator.Id);
        updatedRole.Name.ShouldBe(input.Name);
    }

    [Fact]
    public async Task DeleteAsync()
    {
        //Arrange

        var moderator = await GetRoleAsync("moderator");

        //Act

        await _roleAppService.DeleteAsync(moderator.Id);

        //Assert

        (await FindRoleAsync("moderator")).ShouldBeNull();
    }


    [Fact]
    public async Task Role_Permissions_Should_Deleted_If_Role_Deleted()
    {
        var moderator = await GetRoleAsync("moderator");

        (await _rolePermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, RolePermissionValueProvider.ProviderName, moderator.Name)).IsGranted.ShouldBeFalse();
        await _permissionManager.SetForRoleAsync(moderator.Name, IdentityPermissions.Users.Create, true);
        (await _rolePermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, RolePermissionValueProvider.ProviderName, moderator.Name)).IsGranted.ShouldBeTrue();

        await _roleAppService.DeleteAsync(moderator.Id);
        (await _rolePermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, RolePermissionValueProvider.ProviderName, moderator.Name)).IsGranted.ShouldBeFalse();
    }

    private async Task<IdentityRole> GetRoleAsync(string roleName)
    {
        return (await _roleRepository.GetListAsync()).First(u => u.Name == roleName);
    }

    private async Task<IdentityRole> FindRoleAsync(string roleName)
    {
        return (await _roleRepository.GetListAsync()).FirstOrDefault(u => u.Name == roleName);
    }
}
